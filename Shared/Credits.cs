using DrawnUi.Models;
namespace Christmas;

public sealed partial class ChristmasPage
{
    // Draw text at canvas density, independent of World3D render scale and bloom.
    readonly SkiaShape creditsPanel=new(){
        IsVisible=false,
        InputTransparent=true,
        CornerRadius=18,
        BackgroundColor=Color.FromRgb(7,12,34).WithAlpha(.78f),
        HorizontalOptions=LayoutOptions.Start,
        VerticalOptions=LayoutOptions.Start
    };

    class CardLabel : SkiaRichLabel
    {
        Action activate;

        /// <summary>Label sits in a scrolling list: taps only, no text selection.</summary>
        public bool InList;

        public CardLabel()
        {
            AccessibilityRole=Aria.RoleText;
            this.OnContextMenu((label,e)=>label.OpenCopyMenu(e));
            AccessibilityTextSelectable=true;
        }

        DrawnUi.Views.PopupId copyMenu;

        bool OpenCopyMenu(ContextMenuEventArgs e)
        {
            // Touch selection already has DrawnUI’s inline Copy button.
            if(e.Source==ContextMenuSource.Touch||SelectionLength==0||Superview==null)return false;
            var canvas=Superview;
            var selected=canvas.SelectedText;
            if(string.IsNullOrEmpty(selected))selected=SelectedText;
            canvas.ClosePopupWindow(copyMenu);
            var copy=new SkiaShape {
                CornerRadius=7,
                HorizontalOptions=LayoutOptions.Fill,
                Padding=new Thickness(14,9),
                AccessibilityRole=Aria.RoleMenuItem,
                AccessibilityLabel="Copy",
                AccessibilityCanInteract=true,
                Children={new SkiaRichLabel("Copy"){
                    FontFamily="FontTextTitle",
                    FontSize=15,
                    TextColor=Color.FromRgb(255,247,229),
                    AccessibilityRole=Aria.RolePresentation,
                    InputTransparent=true
                }}
            }.OnHovered((item,on)=>item.BackgroundColor=on?Color.FromRgb(44,58,84):Colors.Transparent)
             .OnTapped((item,tap)=>{
                 if(!IsPrimaryPointer(tap.Parameters))return;
                 Super.SetClipboardText?.Invoke(selected);
                 canvas.ClosePopupWindow(copyMenu);
             });
            copyMenu=canvas.OpenPopupWindow(new SkiaShape {
                WidthRequest=140,
                Padding=new Thickness(4),
                CornerRadius=10,
                BackgroundColor=Color.FromRgb(12,21,40),
                StrokeColor=Color.FromRgb(88,104,139),
                StrokeWidth=1,
                AccessibilityRole=Aria.RoleMenu,
                AccessibilityLabel="Text",
                Children={copy}
            },e.Location);
            return true;
        }

        public void Button(Action action)
        {
            activate=action;
            AccessibilityRole=Aria.RoleButton;
            AccessibilityCanInteract=true;
        }

        public override void OnAccessibilityActivated()=>activate?.Invoke();

        public override ISkiaGestureListener ProcessGestures(SkiaGesturesParameters args,GestureEventProcessingInfo info)
        {
            // Inside a scrolling list a label only takes taps, so drags that start on it scroll list.
            if(InList){
                if(args.Type!=TouchActionResult.Tapped||!IsPrimaryPointer(args)||activate==null)return null;
                activate();
                return this;
            }
            if(args.Type==TouchActionResult.Tapped&&!IsPrimaryPointer(args))return this;
            var selection=base.ProcessGestures(args,info);
            if(selection!=null)return selection;
            if(args.Type==TouchActionResult.Tapped){
                activate?.Invoke();
                return this;
            }
            return args.Type==TouchActionResult.Down?this:null;
        }
    }

    static CardLabel Caption(string text,bool gold=false)=>new(){
        MarkdownEnabled=false,
        Text=text,
        FontFamily="FontTextTitle",
        TextColor=gold?Color.FromRgb(255,211,126):Color.FromRgb(255,247,229),
        HorizontalTextAlignment=DrawTextAlignment.Center,
        HorizontalOptions=LayoutOptions.Start,
        VerticalOptions=LayoutOptions.Start,
        AccessibilityTextSelectable=true
    };

    readonly CardLabel creditsLink=Caption("ABOUT"),readLink=Caption("READ SCROLLER"), transcript=Caption("");
    bool reading;

    void ShowCredits(bool open,bool read)
    {
        reading=open&&read;
        creditsPanel.IsVisible=open;
        readLink.IsVisible=open;
        readLink.Text=reading?"SHOW CREDITS":"READ SCROLLER";
        if(reading)transcript.Text=card.ScrollerText;
        transcript.IsVisible=reading;
        foreach(var (label,_,_) in creditLines)label.IsVisible=open&&!reading;
        LayoutCredits();
    }

    readonly (SkiaRichLabel label,int top,int size)[] creditLines=[
        (Caption("B U I L T   W I T H",true),22,14),
        (Caption("DrawnUI Add3D"),47,40),
        (Caption("DrawnUI Audio   /   6-channel tracker"),115,20),

#if CHRISTMAS_NATIVE

        (Caption("C#   /   "+Card.Host),154,18),

#else

        (Caption("C#   /   Blazor WebAssembly   /   WebGL2"),154,18),

#endif

        (Caption("Snow particles   /   Bloom   /   Depth of field"),190,18),
        (Caption("Reindeer   /   Mint   /   CC0",true),239,16)
    ];

    void AddCredits()
    {
        Children.Add(creditsPanel);
        foreach(var (label,_,_) in creditLines){
            label.IsVisible=false;
            Children.Add(label);
        }
        foreach(var action in new[]{creditsLink,readLink,play}){
            action.TextColor=Color.Parse("#3824A7");
            action.StrokeColor=Colors.White;
            action.StrokeWidth=1.15;
            action.FontAttributes=FontAttributes.Bold;
        }
        creditsLink.Button(card.ToggleCredits);
        readLink.Button(()=>ShowCredits(true,!reading));
        readLink.IsVisible=transcript.IsVisible=false;
        creditLines[0].label.AccessibilityLabel="Built with";
        Children.Add(transcript);
        Children.Add(readLink);
        Children.Add(creditsLink);
        card.CreditsChanged+=(visible,open)=>{
            creditsLink.IsVisible=visible;
            play.IsVisible=visible&&!open;

            UpdateChannels();
            creditsLink.Text=open?"BACK":"ABOUT";
            ShowCredits(open,false);
        };
    }

    internal static double BottomSafe =>
#if IOS && !MACCATALYST

        Super.Screen.BottomInset;

#else

        0;

#endif

    protected override void OnLayoutChanged()
    {
        base.OnLayoutChanged();

#if CHRISTMAS_NATIVE

        windowResized?.Invoke();

#endif

        LayoutCredits();
    }

    void LayoutCredits()
    {
        double w=MeasuredSize.Units.Width,h=MeasuredSize.Units.Height;
        if(w<=0||h<=0)return;
        bool portrait=w/h<1.04;
        card.LayoutScroller(w,h-BottomSafe,portrait);
        bool above=CardQuality.IsMobile&&card.ShowChannels;
        fps.HorizontalOptions=fps.VerticalOptions=above?LayoutOptions.Start:LayoutOptions.End;

#if IOS && !MACCATALYST

        double topInset=Super.Screen.TopInset;
        if(settingsButton!=null)settingsButton.Margin=new Thickness(0,topInset+6,6,0);
        if(settingsPanel!=null){
            settingsPanel.Margin=new Thickness(0,topInset+52,8,8+BottomSafe);
            settingsPanel.MaximumHeightRequest=settingsContent+settingsPanel.Margin.VerticalThickness;
        }
        fps.Margin=above?new Thickness(10,topInset+10,0,0):new Thickness(0,0,10,(card.IsPlaying?Math.Ceiling(h*.14):7)+BottomSafe);

#else

        fps.Margin=above?new Thickness(10,10,0,0):new Thickness(0,0,10,(card.IsPlaying?Math.Ceiling(h*.14):7)+BottomSafe);

#endif

        double scale=Math.Min(portrait?w*.93/460:w*.355/460,h*(portrait?.325:.39)/284);
        double width=460*scale;
        double x=Math.Round((portrait?.5:.206)*w-width/2);
        double y=Math.Round((portrait?.202:.247)*h-142*scale);
        creditsPanel.Margin=new Thickness(x,y,0,0);
        creditsPanel.WidthRequest=width;
        creditsPanel.HeightRequest=284*scale;
        foreach(var (label,top,size) in creditLines){
            label.Margin=new Thickness(x,Math.Round(y+top*scale),0,0);
            label.WidthRequest=width;
            label.FontSize=Math.Round(size*scale);
        }
        creditsLink.WidthRequest=Math.Min(.27*w,Math.Max(74,.12*h));
        creditsLink.FontSize=Math.Clamp(Math.Round(.021*h),13,21);
        readLink.FontSize=creditsLink.FontSize;
        readLink.WidthRequest=w*.46;
        readLink.Margin=new Thickness(.27*w,Math.Round(.948*(h-BottomSafe)-creditsLink.FontSize*.72),0,0);
        if(reading){
            double box=Math.Min(w*.94,Math.Min(680,h*1.45));
            double tall=Math.Min(h*.74,Math.Max(320,box*.69));
            double left=Math.Round((w-box)/2),top=Math.Round((h-tall)*.44);
            creditsPanel.Margin=new Thickness(left,top,0,0);
            creditsPanel.WidthRequest=box;
            creditsPanel.HeightRequest=tall;
            transcript.Margin=new Thickness(left+16,top+18,0,0);
            transcript.WidthRequest=box-32;
            transcript.HeightRequest=tall-36;
            transcript.VerticalTextAlignment=TextAlignment.Center;
            transcript.FontSize=Math.Min(18,Math.Floor(Math.Sqrt((box-32)*(tall-36)/Math.Max(440,transcript.Text.Length*1.15))));
            transcript.LineSpacing=1.25;
        }
        PositionClock(w,h,portrait);
        creditsLink.Margin=new Thickness(0,Math.Round(.948*(h-BottomSafe)-creditsLink.FontSize*.72),0,0);
    }
}
