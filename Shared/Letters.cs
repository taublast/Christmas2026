namespace Christmas;

internal static class Countdown
{
    // Test clock: CHRISTMAS_NOW=2026-12-25T00:14:50 starts card at that moment, time then runs on.
    static readonly TimeSpan shift=DateTime.TryParse(Environment.GetEnvironmentVariable("CHRISTMAS_NOW"),
        System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var start)?start-DateTime.Now:TimeSpan.Zero;

    internal static DateTime Now=>DateTime.Now+shift;

    /// <summary>
    /// Before December 25: time left. First 15 minutes of Christmas: zero (greeting shows).
    /// Then until year ends: time since Christmas began, counting up.
    /// </summary>
    internal static (TimeSpan span,bool after) At(DateTime now)
    {
        var date=new DateTime(now.Year,12,25);
        if(now<date)return (date-now,false);
        var since=now-date;
        return since<TimeSpan.FromMinutes(15)?(TimeSpan.Zero,false):(since,true);
    }
}

sealed partial class Card
{
    static SKTypeface Face(string path)
    {
        using var stream=typeof(Card).Assembly.GetManifestResourceStream("Christmas."+path);
        return SKTypeface.FromStream(stream);
    }

    bool showCredits;
    public event Action<bool,bool> CreditsChanged;

    void UpdateCredits()=>CreditsChanged?.Invoke(!playing,showCredits);

    internal bool CanPreviewChristmas {get;private set;}
    internal bool PreviewChristmas {get;private set;}

    internal void ToggleChristmasPreview()
    {
        if(!CanPreviewChristmas)return;
        PreviewChristmas=!PreviewChristmas;
        if(PreviewChristmas){
            if(showCredits)ToggleCredits();
            burst=0;
        }
        Update();
    }

    internal bool ShowClock=>!showCredits&&(PreviewChristmas||!playing||(!profile&&lastRow>=192));

    internal bool IsPlaying=>playing;

    internal bool ShowChannels=>withCandles&&playing;

    internal bool ChannelMuted(int i)=>muted[i];

    internal bool FixedDigits=>checkDigits;
}

public sealed partial class ChristmasPage
{

    static void ApplyChristmasTitle(SkiaRichLabel title)
    {
        title.FontFamily="ChristmasScript";
        title.TextColor=Color.Parse("#FFD374");
        title.GradientByLines=true;
        title.FillGradient=new SkiaGradient{
            Type=GradientType.Linear,
            StartXRatio=0,
            StartYRatio=0,
            EndXRatio=0,
            EndYRatio=1,
            Colors=[Color.Parse("#FFAC39"),Color.Parse("#FFE79B"),Color.Parse("#FFBC60"),
                    Color.Parse("#E69EDB"),Color.Parse("#AB8BFF")],
            ColorPositions=[0,.28,.47,.65,.85]
        };
    }

    readonly CardLabel heading=Caption("C O U N T D O W N   T O"), title=Caption("Christmas"),
        wish=Caption("To our .NET community!"),play=Caption(StartPrompt);

#if IOS && !MACCATALYST

    const string StartPrompt="PAN TO MOVE\u2002-\u2002TAP TO START";

#else

    const string StartPrompt="PAN TO MOVE - TAP TO START";

#endif

    readonly SkiaRichLabel[] digits=[Caption("00",true),Caption("00",true),Caption("00",true),Caption("00",true)];
    readonly SkiaRichLabel[] units=[Caption("DAYS"),Caption("HOURS"),Caption("MINUTES"),Caption("SECONDS")];
    static readonly string[] Channels=["BELL","BASS","ARP","BEAT","ECHO","CHIP"];
    readonly CardLabel[] channels=Channels.Select(text=>Caption(text)).ToArray();
    long shownSecond=-1;
    float phase;
    double clockScale;

    void AddClock()
    {
        title.AccessibilityRole=DrawnUi.Models.Aria.RoleHeading;
        heading.AccessibilityRole=DrawnUi.Models.Aria.RoleText;
        play.Button(card.ToggleShow);
        for(int i=0;i<channels.Length;i++){
            int channel=i;
            channels[i].Button(()=>card.ToggleChannel(channel));
            channels[i].AccessibilityLabel="Mute "+Channels[i];
            channels[i].StrokeColor=Color.FromRgb(23,17,44);
            channels[i].StrokeWidth=.85;
        }
        ApplyChristmasTitle(title);
        title.DropShadowColor=Color.FromRgb(83,47,161).WithAlpha(.65f);
        title.DropShadowSize=2;
        Children.Add(heading);Children.Add(title);Children.Add(wish);Children.Add(play);
        for(int i=0;i<4;i++){
            digits[i].FontFamily="ChristmasDigits";
            units[i].AccessibilityRole=DrawnUi.Models.Aria.RolePresentation;
            digits[i].AccessibilityRole=i<3?DrawnUi.Models.Aria.RoleText:DrawnUi.Models.Aria.RolePresentation; // seconds stay silent
            Children.Add(digits[i]);Children.Add(units[i]);
        }
        foreach(var label in channels){
            label.IsVisible=false;
            Children.Add(label);
        }
        UpdateClock(0);
    }

    void PositionClock(double w,double h,bool portrait)
    {
        double s=clockScale=portrait?Math.Min(w/555,h/1030):Math.Min(w/1430,h/890);
        double x=w*(portrait?.5:.206),y=h*(portrait?.205:.247);

        void Line(SkiaRichLabel label,double center,double top,double width,double size)
        {
            label.Margin=new Thickness(Math.Round(center-width/2),Math.Round(top),0,0);
            label.WidthRequest=Math.Round(width);
            label.FontSize=Math.Round(size);
        }

        Line(heading,x,y-149*s,485*s,Math.Max(10,17*s));
        Line(title,x,y-124*s,535*s,128*s);
        Line(wish,x,y+49*s,500*s,32*s);
        for(int i=0;i<4;i++){
            double cx=x+(i-1.5)*120*s;
            Line(digits[i],cx,y+21*s,120*s,80*s);
            // Small windows: size floor follows slot width, so longest word (SECONDS) stays on 1 line.
            Line(units[i],cx,y+119*s,120*s,Math.Max(Math.Min(9,22*s),15*s));
        }
        shownSecond=-1;

        double promptSize=Math.Min(Math.Floor(w*.032),creditsLink.FontSize);
        Line(play,w/2,.948*(h-BottomSafe)-promptSize*.72,w*.52,promptSize);
        var (left,width,labelY)=card.SetChannels(w,h);
        for(int i=0;i<6;i++){
            double size=Math.Clamp(Math.Round(width/28),10,18);
            channels[i].CharacterSpacing=1+size*.07;
            Line(channels[i],left+width*(i+.5)/6,labelY-.7*size,width/6,size);
        }
    }

    void UpdateClock(float dt)
    {
        phase+=dt;
        bool visible=card.ShowClock;
        if(title.IsVisible!=visible){
            heading.IsVisible=title.IsVisible=visible;
            wish.IsVisible=false;
            foreach(var label in digits)label.IsVisible=false;
            foreach(var label in units)label.IsVisible=false;
            shownSecond=-1;
        }
        if(!visible)return;
        var (left,after)=card.PreviewChristmas?(TimeSpan.Zero,false):
            card.FixedDigits?(new TimeSpan(8,18,38,58),false):Countdown.At(Countdown.Now);
        bool selecting=digits[3].SelectionLength>0||title.SelectionLength>0;
        if(selecting&&shownSecond!=-1&&(shownSecond==0)==(left==TimeSpan.Zero))return;
        title.RotationY=4*Math.Sin(phase*.61);
        // Counting down shows second still running; counting up shows seconds already passed.
        long total=after?(long)Math.Floor(left.TotalSeconds):(long)Math.Ceiling(left.TotalSeconds);
        long shown=after?-total-1:total;
        if(shown!=shownSecond){
            shownSecond=shown;
            bool merry=!after&&total==0;
            wish.IsVisible=merry;
            heading.AccessibilityLabel=merry?"Merry":after?"Time after":"Countdown to";
            heading.Text=merry?"M E R R Y":after?"T I M E   A F T E R":"C O U N T D O W N   T O";
            var t=TimeSpan.FromSeconds(total);
            Span<int> values=stackalloc int[]{t.Days,t.Hours,t.Minutes,t.Seconds};
            for(int i=0;i<4;i++){
                digits[i].IsVisible=units[i].IsVisible=!merry;
                digits[i].Text=values[i].ToString("00");
                if(i<3)digits[i].AccessibilityLabel=$"{values[i]} {units[i].Text.ToLowerInvariant()}";
                if(clockScale>0)digits[i].FontSize=Math.Round(clockScale*(values[i]>99?62:80));
            }
        }
        double age=after?left.TotalSeconds-total:total-left.TotalSeconds;
        digits[3].RotationX=card.FixedDigits||!after&&total==0?0:age<.16?48*Math.Pow(1-age/.16,2):age>.9?-48*Math.Pow((age-.9)/.1,2):0;
    }

    void UpdateChannels()
    {
        for(int i=0;i<channels.Length;i++){
            var label=channels[i];
            label.IsVisible=card.ShowChannels;
            bool muted=card.ChannelMuted(i);
            label.AccessibilityIsPressed=muted;
            label.Text=muted?"OFF":Channels[i];
            label.TextColor=muted?Color.FromRgb(255,145,122):InstrumentGold;
        }
    }
}
