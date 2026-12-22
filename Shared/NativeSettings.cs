#if CHRISTMAS_NATIVE
namespace Christmas;

public sealed partial class ChristmasPage
{

#if IOS && !MACCATALYST

    SkiaShape settingsButton,settingsPanel;

#endif

    // Desktop heads and Android set these before creating page. Row hides where unset.
    public static Action<bool> SetFullScreen;
    bool fullScreen;

    /// <summary>Heads call once their window exists, to bring back saved full screen.</summary>
    public void RestoreWindow()
    {
        if(fullScreen)SetFullScreen?.Invoke(true);
    }

    static string SettingsFile=>Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Christmas2026","settings.txt");

    static string Pack(CardQuality q)=>string.Join(',',q.Base,q.Minimum,q.Shadows,q.Probe,q.Msaa,q.Smaa?1:0,
        q.Focus,q.Bloom,q.Lights?1:0,q.Snow,q.AutoBudget?1:0,q.Lod,q.LightCount);

    static CardQuality Unpack(string text)
    {
        var n=text.Split(',').Select(int.Parse).ToArray();
        return n.Length!=13?null:new(n[0],n[1],n[2],n[3],n[4],n[5]>0,n[6],n[7],n[8]>0,n[9],n[10]>0,n[11],n[12]);
    }

    void AddSettings()
    {
        string[] names=["Low","Medium","High","Ultra"];
        var presets=Enumerable.Range(0,4).Select(CardQuality.Preset).ToArray();
        var ranges=new CardQuality[4];
        int level=CardQuality.DefaultLevel;
        bool syncing=false,effects=false;
        // Sweeps, smoke runs and test switches measure stock presets.
        bool keep=!card.Testing&&!card.FixedQuery&&!card.Profiling&&
            !Environment.GetEnvironmentVariables().Keys.Cast<string>().Any(k=>k.StartsWith("CHRISTMAS_"));
        if(keep)try{
            foreach(var line in File.ReadAllLines(SettingsFile)){
                int cut=line.IndexOf('=');
                if(cut<1)continue;
                string key=line[..cut],value=line[(cut+1)..];
                if(key=="level")level=Math.Clamp(int.Parse(value),0,3);
                else if(key=="fps")ShowFps=value=="1";
                else if(key=="full")fullScreen=value=="1";
                else if(key.Length==2&&key[0]=='q'&&key[1] is >='0' and <='3'&&Unpack(value) is {} q)presets[key[1]-'0']=q;
            }
        }catch{ /* First launch or unreadable file: stock presets. */ }

        void Save()
        {
            if(!keep)return;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));
                File.WriteAllLines(SettingsFile,new[]{"level="+level,"fps="+(ShowFps?1:0),"full="+(fullScreen?1:0)}
                    .Concat(presets.Select((q,i)=>"q"+i+"="+Pack(q))));
            }catch{ /* Settings stay for this launch. */ }
        }

        var ink=Color.FromRgb(13,19,42);
        // Switch rows come first: Full screen where head offers it, then Display FPS.
        int switches=SetFullScreen==null?1:2;
        // Rows below switches: Graphics / Effects heading, then dials.
        int top=switches*38;

        var panel=new SkiaShape{
            WidthRequest=292,
            HeightRequest=(card.CanPreviewChristmas?354:314)+top,
            CornerRadius=16,
            Margin=new Thickness(0,52,8,0),
            HorizontalOptions=LayoutOptions.End,
            VerticalOptions=LayoutOptions.Start,
            BackgroundColor=ink.WithAlpha(.97f),
            StrokeColor=Color.FromRgb(89,95,136),
            StrokeWidth=1,

            // Panel sits over 3D that repaints every frame: one picture, redrawn when a setting changes.
            UseCache=SkiaCacheType.GPU, // !!!
            IsVisible=false
        };

        var dismiss=new SkiaShape{
            HorizontalOptions=LayoutOptions.Fill,
            VerticalOptions=LayoutOptions.Fill,
            BackgroundColor=Colors.Transparent,
            IsVisible=false
        };
        
        var button=new SkiaShape{
            WidthRequest=44,
            HeightRequest=44,
            CornerRadius=22,
            Margin=new Thickness(0,6,6,0),
            HorizontalOptions=LayoutOptions.End,
            VerticalOptions=LayoutOptions.Start,
            BackgroundColor=ink.WithAlpha(.88f),
            StrokeWidth=0,
            UseCache=SkiaCacheType.Operations,
            AccessibilityLabel="Graphics settings",
            AccessibilityRole=DrawnUi.Models.Aria.RoleButton,
            AccessibilityCanInteract=true
        };

        var icon=new SkiaSvg{
            WidthRequest=23,
            HeightRequest=23,
            HorizontalOptions=LayoutOptions.Center,
            VerticalOptions=LayoutOptions.Center,
            TintColor=InstrumentGold,
            InputTransparent=true,
            AccessibilityRole=DrawnUi.Models.Aria.RolePresentation
        };

        button.Children.Add(icon);
        const string gear="""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><g fill="none" stroke="white" stroke-width="2" stroke-linejoin="round"><path d="M10 2h4l.6 2.7 2 .9L19 4.2l2.8 3-1.6 2.3.7 2 2.1.6v3.1l-2.7.5-1 1.9.9 2.3-3 2-2-1.6-2 .4-.8 2.3H9.5l-.7-2.8-2-.9-2.3 1-2-3 1.4-2-.6-2.2L1 12V9l2.9-.5 1-1.9-.7-2 3-2 2 1.5Z"/><circle cx="12" cy="12" r="3.5"/></g></svg>""";
        const string close="""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path d="M5 5L19 19M19 5L5 19" fill="none" stroke="white" stroke-width="2"/></svg>""";

        void Open(bool show)
        {
            dismiss.IsVisible=panel.IsVisible=show;
            icon.SvgString=show?close:gear;
            button.AccessibilityLabel=show?"Close settings":"Graphics settings";
        }

        button.OnTapped((_,e)=>{if(SkiaControl.IsPrimaryPointer(e.Parameters))Open(!panel.IsVisible);});
        dismiss.OnTapped((_,e)=>{if(SkiaControl.IsPrimaryPointer(e.Parameters))Open(false);});
        panel.OnTapped((_,_)=>{});

#if IOS && !MACCATALYST

        settingsButton=button;
        settingsPanel=panel;

#endif

        Children.Add(dismiss);
        Children.Add(panel);
        Children.Add(button);
        Open(false);

        CardLabel Label(string text,int x,int y,int width,bool gold=false)
        {
            var label=Caption(text,gold);
            label.FontSize=13;
            label.WidthRequest=width;
            label.Margin=new Thickness(x,y,0,0);
            panel.Children.Add(label);
            return label;
        }

        var updates=new List<Action>();

        CardQuality Current()=>presets[level];

        void Refresh()
        {
            syncing=true;
            try{foreach(var update in updates)update();}
            finally{syncing=false;}
        }

        void Apply(CardQuality q)
        {
            presets[level]=q;
            card.Tune(q);
            Refresh();
            Save();
        }

        void Switch(int row,string title,bool on,Action<bool> change)
        {
            Label(title,8,13+row*38,150);
            var toggle=new SkiaSwitch{
                AccessibilityLabel=title,
                IsToggled=on,
                ColorFrameOn=Color.FromRgb(164,149,255),
                ColorFrameOff=Color.FromRgb(76,82,110),
                ColorThumbOn=Colors.White,
                ColorThumbOff=Colors.White,
                WidthRequest=44,
                HeightRequest=25,
                Margin=new Thickness(0,10+row*38,10,0),
                HorizontalOptions=LayoutOptions.End,
                VerticalOptions=LayoutOptions.Start
            };
            toggle.Toggled+=(_,value)=>change(value);
            panel.Children.Add(toggle);
        }

        // Both tabs keep these rows.
        if(SetFullScreen!=null)
            Switch(0,"Full screen",fullScreen,on=>{fullScreen=on;SetFullScreen(on);Save();Open(false);});
        Switch(switches-1,"Display FPS",ShowFps,on=>{ShowFps=on;Save();});

        var heading=Label("Graphics",12,13+top,115);
        var tab=Label("Effects ›",168,6+top,110,true);
        tab.Padding=new Thickness(0,7);
        tab.Button(()=>{effects=!effects;Refresh();});
        updates.Add(()=>{
            heading.Text=effects?"Effects":"Graphics";
            tab.Text=effects?"‹ Graphics":"Effects ›";
        });

        void Dial(int index,string title,int min,int max,int step,Func<int> get,Action<int> change,
            Func<int,string> format=null,bool second=false)
        {
            int y=50+top+index*52;
            var label=Label(title,8,y+11,112);
            var value=Label("",223,y+11,65,true);
            var dial=new SkiaSlider{
                AccessibilityLabel=title,
                Min=min,
                Max=max,
                Step=step,
                End=get(),
                WidthRequest=108,
                HeightRequest=40,
                Margin=new Thickness(117,y,0,0),
                HorizontalOptions=LayoutOptions.Start,
                VerticalOptions=LayoutOptions.Start,
                TrackColor=Color.FromRgb(76,82,110),
                TrackSelectedColor=Color.FromRgb(164,149,255),
                ThumbColor=Colors.White
            };
            dial.EndChanged+=(_,v)=>{
                int n=Math.Clamp((int)Math.Round(v/step)*step,min,max);
                if(!syncing&&effects==second&&n!=get())change(n);
            };
            panel.Children.Add(dial);
            updates.Add(()=>{
                label.IsVisible=dial.IsVisible=value.IsVisible=second==effects;
                int n=get();
                dial.End=n;
                value.Text=format?.Invoke(n)??n+"%";
            });
        }

        void Range(int min,int max)
        {
            var q=Current();
            if(min==max&&q.Adaptive)ranges[level]=q;
            Apply(q with {Minimum=min,Base=max,AutoBudget=false});
        }

        Dial(0,"Quality",0,3,1,()=>level,n=>{level=n;card.Tune(Current());Refresh();Save();},n=>names[n]);
        Dial(1,"LOD",25,100,5,()=>Current().Lod,n=>Apply(Current() with {Lod=n}));
        Dial(2,"Minimum",25,100,5,()=>Current().Minimum,n=>Range(n,Math.Max(n,Current().Base)));
        Dial(3,"Maximum",25,100,5,()=>Current().Base,n=>Range(Math.Min(n,Current().Minimum),n));

        // Row under dials.
        int foot=262+top;
        var adaptive=Label("",8,foot,170,true);
        adaptive.Padding=new Thickness(0,8);
        adaptive.Button(()=>{
            var q=Current();
            if(q.Adaptive){Range(100,100);return;}
            var range=ranges[level]??CardQuality.Preset(level);
            if(!range.Adaptive)range=CardQuality.Preset(2);
            Apply(q with {Minimum=range.Minimum,Base=range.Base,AutoBudget=range.AutoBudget});
        });
        updates.Add(()=>{
            var q=Current();
            adaptive.Text=q.Adaptive?"Adaptive · On":q.Base==100?"Adaptive · Off":"Fixed "+q.Base+"%";
            adaptive.IsVisible=!effects;
        });
        var reset=Label("Reset",183,foot,96,true);
        reset.Padding=new Thickness(0,8);
        reset.Button(()=>{ranges[level]=null;Apply(CardQuality.Preset(level));});

        Dial(0,"Snow opacity",0,100,10,()=>Current().Snow,n=>Apply(Current() with {Snow=n}),second:true);
        Dial(1,"Depth of field",0,150,10,()=>Current().Focus,n=>Apply(Current() with {Focus=n}),second:true);
        Dial(2,"Bloom",0,150,10,()=>Current().Bloom,n=>Apply(Current() with {Bloom=n}),second:true);
        Dial(3,"MSAA",0,4,CardQuality.MsaaStep,()=>Current().Msaa,n=>Apply(Current() with {Msaa=n}),CardQuality.MsaaLabel,true);

        // SMAA runs on OpenGL heads only. Vulkan and Metal heads keep full-width lights toggle.
        bool smaa=OperatingSystem.IsWindows()||OperatingSystem.IsLinux();
        if(smaa){
            var edges=Label("",8,foot,84,true);
            edges.Padding=new Thickness(0,8);
            edges.Button(()=>Apply(Current() with {Smaa=!Current().Smaa}));
            updates.Add(()=>{edges.IsVisible=effects;edges.Text="SMAA · "+(Current().Smaa?"On":"Off");});
        }
        var lights=Label("",smaa?94:8,foot,smaa?86:170,true);
        lights.Padding=new Thickness(0,8);
        lights.Button(()=>Apply(Current() with {Lights=!Current().Lights}));
        updates.Add(()=>{lights.IsVisible=effects;lights.Text=(smaa?"Lights · ":"Point lights · ")+(Current().Lights?"On":"Off");});

        if(card.CanPreviewChristmas){
            var preview=Label("",12,305+top,268,true);
            preview.BackgroundColor=Color.FromRgb(48,47,92);
            preview.Padding=new Thickness(0,9);
            preview.Button(()=>{card.ToggleChristmasPreview();Refresh();Open(false);});
            updates.Add(()=>preview.Text=card.PreviewChristmas?"Restore live countdown":"Preview Christmas · 0");
        }

        if(keep)card.Tune(Current());
        Refresh();
    }
}
#endif
