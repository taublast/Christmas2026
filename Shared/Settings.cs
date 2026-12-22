namespace Christmas;

public sealed partial class ChristmasPage
{

#if IOS && !MACCATALYST

    SkiaShape settingsButton,settingsPanel;

#endif

    double settingsContent;
    Action windowResized;
    Action<bool> showSettings;
    Func<bool> settingsShown;

    // Desktop heads and Android set these before creating page. Row hides where unset.
    public static Action<bool> SetFullScreen;

    /// <summary>Head reports real window state to callback. Full screen can end outside settings (Esc, system button).</summary>
    public static Action<Action<bool>> ReadFullScreen;

    /// <summary>
    /// Optional. Head may hold back saving a full screen change it did not ask for,
    /// and drop it when app turns out to be quitting. Null: saved at once.
    /// </summary>
    public static Action<Action> SaveWindowChange;
    bool fullScreen;

    /// <summary>Heads call once their window exists, to bring back saved full screen.</summary>
    public void RestoreWindow()
    {
        restored=true;
        if(fullScreen)SetFullScreen?.Invoke(true);
    }

    // Until saved full screen is applied, window state says nothing: do not let it overwrite saved choice.
    bool restored;

#if CHRISTMAS_NATIVE

    // Mac: Application Support. Local application data maps into Documents there,
    // and macOS asks permission for Documents before first window.
    static string SettingsFile=>Path.Combine(CardQuality.IsMac
        ?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Library","Application Support")
        :Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Christmas2026","settings.txt");

    static string[] ReadSaved()=>File.ReadAllLines(SettingsFile);

    static void WriteSaved(IEnumerable<string> lines)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile));
        File.WriteAllLines(SettingsFile,lines);
    }

#else

    // Browser keeps same lines as one item of its own storage.
    const string StorageKey="xmas3d.settings";

    static string[] ReadSaved()
    {
        using var storage=System.Runtime.InteropServices.JavaScript.JSHost.GlobalThis.GetPropertyAsJSObject("localStorage");
        return storage.GetPropertyAsString(StorageKey).Split('\n');
    }

    static void WriteSaved(IEnumerable<string> lines)
    {
        using var storage=System.Runtime.InteropServices.JavaScript.JSHost.GlobalThis.GetPropertyAsJSObject("localStorage");
        storage.SetProperty(StorageKey,string.Join('\n',lines));
    }

#endif

    static string Pack(CardQuality q)=>string.Join(',',q.Base,q.Minimum,q.Shadows,q.Probe,q.Msaa,q.Smaa?1:0,
        q.Focus,q.Bloom,q.Lights?1:0,q.Snow,q.AutoBudget?1:0,q.Lod,q.LightCount);

    static CardQuality Unpack(string text)
    {
        var n=text.Split(',').Select(int.Parse).ToArray();
        return n.Length!=13?null:new(n[0],n[1],n[2],n[3],n[4],n[5]>0,n[6],n[7],n[8]>0,n[9],n[10]>0,n[11],n[12]);
    }

    /// <summary>Settings panel: every touch inside stays inside, so layers under it never take a drag away from its list.</summary>
    sealed class Panel : SkiaShape
    {
        public override ISkiaGestureListener ProcessGestures(SkiaGesturesParameters args,GestureEventProcessingInfo info)
            =>base.ProcessGestures(args,info)??this;
    }

    void AddSettings()
    {
        string[] names=["Low","Medium","High","Ultra"];
        var presets=Enumerable.Range(0,4).Select(CardQuality.Preset).ToArray();
        var ranges=new CardQuality[4];
        int level=CardQuality.DefaultLevel;
        bool syncing=false;
        // Sweeps, smoke runs and test switches measure stock presets.
        bool keep=!card.Testing&&!card.FixedQuery&&!card.Profiling&&
            !Environment.GetEnvironmentVariables().Keys.Cast<string>().Any(k=>k.StartsWith("CHRISTMAS_"));
        if(keep)try{
            foreach(var line in ReadSaved()){
                int cut=line.IndexOf('=');
                if(cut<1)continue;
                string key=line[..cut],value=line[(cut+1)..];
                if(key=="level")level=Math.Clamp(int.Parse(value),0,3);
                else if(key=="fps")ShowFps=value=="1";
                else if(key=="sound")card.SoundOn=value=="1";
                else if(key=="full")fullScreen=value=="1";
                else if(key.Length==2&&key[0]=='q'&&key[1] is >='0' and <='3'&&Unpack(value) is {} q)presets[key[1]-'0']=q;
            }
        }catch{ /* First launch or unreadable file: stock presets. */ }

#if !CHRISTMAS_NATIVE

        // Browser: full screen goes through page script (index.html) and never starts by itself.
        // Row hides where browser has no full screen (iPhone).
        var window=System.Runtime.InteropServices.JavaScript.JSHost.GlobalThis;
        fullScreen=false;
        restored=true;
        if(window.GetPropertyAsBoolean("christmasCanFull")){
            SetFullScreen=on=>window.SetProperty("christmasFull",on);
            ReadFullScreen=report=>report(window.GetPropertyAsBoolean("christmasFull"));
        }

        // Address may pick preset: ?graphics=High. Test addresses with fixed values show those values.
        using(var location=window.GetPropertyAsJSObject("location")){
            string pick=(location?.GetPropertyAsString("search")??"").TrimStart('?').Split('&')
                .FirstOrDefault(o=>o.StartsWith("graphics="))?[9..];
            int chosen=Array.FindIndex(names,n=>string.Equals(n,pick,StringComparison.OrdinalIgnoreCase));
            if(chosen>=0)level=chosen;
        }
        if(card.FixedQuery)presets[level]=card.Quality;

#endif

        void Save()
        {
            if(!keep)return;
            try{
                WriteSaved(new[]{"level="+level,"fps="+(ShowFps?1:0),"full="+(fullScreen?1:0),"sound="+(card.SoundOn?1:0)}
                    .Concat(presets.Select((q,i)=>"q"+i+"="+Pack(q))));
            }catch{ /* Settings stay for this launch. */ }
        }

        var ink=Color.FromRgb(13,19,42);

        // Every setting sits in one list that scrolls inside panel.
        // List is one GPU picture over 3D that repaints every frame; it redraws only when a setting changes.
        var list=new SkiaLayer{
            UseCache=SkiaCacheType.GPU
        };

        var scroll=new SkiaScroll{
            HorizontalOptions=LayoutOptions.Fill,
            VerticalOptions=LayoutOptions.Fill,
            Content=list
        };

        var panel=new Panel{
            WidthRequest=292,
            CornerRadius=16,
            Margin=new Thickness(0,52,8,8),
            HorizontalOptions=LayoutOptions.End,
            VerticalOptions=LayoutOptions.Fill,
            BackgroundColor=ink.WithAlpha(.97f),
            StrokeColor=Color.FromRgb(89,95,136),
            StrokeWidth=1,
            IsVisible=false,
            Children={scroll}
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

        // Runs each time panel opens. Set once rows exist.
        Action opened=null;

        void Open(bool show)
        {
            if(show)opened?.Invoke();
            dismiss.IsVisible=panel.IsVisible=show;
            icon.SvgString=show?close:gear;
            button.AccessibilityLabel=show?"Close settings":"Graphics settings";
        }

        button.OnTapped((_,e)=>{if(SkiaControl.IsPrimaryPointer(e.Parameters))Open(!panel.IsVisible);});
        dismiss.OnTapped((_,e)=>{if(SkiaControl.IsPrimaryPointer(e.Parameters))Open(false);});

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
            label.InList=true;
            label.AccessibilityTextSelectable=false;
            label.WidthRequest=width;
            label.Margin=new Thickness(x,y,0,0);
            list.Children.Add(label);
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

        // Next row's top inside list.
        int y=6;

        // Text toggle: name at left, gold state at right, whole row taps.
        void Toggle(string title,Func<string> state,Action change)
        {
            var hit=Label("",8,y,276);
            hit.HeightRequest=38;
            hit.Button(change);
            var name=Label(title,8,y+10,112);
            name.InputTransparent=true;
            var value=Label("",223,y+10,65,true);
            value.InputTransparent=true;
            updates.Add(()=>{
                value.Text=state();
                hit.AccessibilityLabel=title+", "+value.Text;
            });
            y+=38;
        }

        string OnOff(bool on)=>on?"On":"Off";

        void Dial(string title,int min,int max,int step,Func<int> get,Action<int> change,Func<int,string> format=null)
        {
            Label(title,8,y+11,112);
            var value=Label("",223,y+11,65,true);
            var dial=new SkiaSlider{
                AccessibilityLabel=title,
                // Slider default is ImageDoubleBuffered: its background bake can land after list cache is recorded.
                UseCache=SkiaCacheType.Image,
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
                if(!syncing&&n!=get())change(n);
            };
            list.Children.Add(dial);
            updates.Add(()=>{
                int n=get();
                dial.End=n;
                value.Text=format?.Invoke(n)??n+"%";
            });
            y+=52;
        }

        void Range(int min,int max)
        {
            var q=Current();
            if(min==max&&q.Adaptive)ranges[level]=q;
            Apply(q with {Minimum=min,Base=max,AutoBudget=false});
        }

        // Order: window, sound, counter, overall quality, resolution, detail, edges, effects, lights, reset.
        if(SetFullScreen!=null)
            Toggle("Full screen",()=>OnOff(fullScreen),()=>{fullScreen=!fullScreen;SetFullScreen(fullScreen);Save();Refresh();Open(false);});
        Toggle("Sound",()=>OnOff(card.SoundOn),()=>{card.SoundOn=!card.SoundOn;Save();Refresh();});
        Toggle("Display FPS",()=>OnOff(ShowFps),()=>{ShowFps=!ShowFps;Save();Refresh();});

        Dial("Quality",0,3,1,()=>level,n=>{level=n;card.Tune(Current());Refresh();Save();},n=>names[n]);

        if(ResolutionSettings){
            Toggle("Adaptive",()=>Current().Adaptive?"On":Current().Base==100?"Off":"Fixed "+Current().Base+"%",()=>{
                var q=Current();
                if(q.Adaptive){Range(100,100);return;}
                var range=ranges[level]??CardQuality.Preset(level);
                if(!range.Adaptive)range=CardQuality.Preset(2);
                Apply(q with {Minimum=range.Minimum,Base=range.Base,AutoBudget=range.AutoBudget});
            });
            Dial("Minimum",25,100,5,()=>Current().Minimum,n=>Range(n,Math.Max(n,Current().Base)));
            Dial("Maximum",25,100,5,()=>Current().Base,n=>Range(Math.Min(n,Current().Minimum),n));
        }
        Dial("LOD",25,100,5,()=>Current().Lod,n=>Apply(Current() with {Lod=n}));

        Dial("MSAA",0,4,CardQuality.MsaaStep,()=>Current().Msaa,n=>Apply(Current() with {Msaa=n}),CardQuality.MsaaLabel);
        // SMAA runs on OpenGL heads only.
        if(OperatingSystem.IsWindows()||OperatingSystem.IsLinux()||CardQuality.IsBrowser)
            Toggle("SMAA",()=>OnOff(Current().Smaa),()=>Apply(Current() with {Smaa=!Current().Smaa}));

        if(CardQuality.IsBrowser){
            int[] shadows=[0,256,512,1024,2048],probes=[0,32,64,128,256];

            string Pixels(int size)=>size==0?"Off":size+" px";

            // Either pass can be off, not both: turning one off brings other back at its smallest size.
            Dial("Shadow map",0,4,1,()=>Math.Max(0,Array.IndexOf(shadows,Current().Shadows)),
                i=>Apply(Current() with {Shadows=shadows[i],Probe=i==0&&Current().Probe==0?probes[1]:Current().Probe}),i=>Pixels(shadows[i]));
            Dial("Reflections",0,4,1,()=>Math.Max(0,Array.IndexOf(probes,Current().Probe)),
                i=>Apply(Current() with {Probe=probes[i],Shadows=i==0&&Current().Shadows==0?shadows[1]:Current().Shadows}),i=>Pixels(probes[i]));
        }

        Dial("Depth of field",0,150,10,()=>Current().Focus,n=>Apply(Current() with {Focus=n}));
        Dial("Bloom",0,150,10,()=>Current().Bloom,n=>Apply(Current() with {Bloom=n}));
        Dial("Snow opacity",0,100,10,()=>Current().Snow,n=>Apply(Current() with {Snow=n}));
        Toggle("Point lights",()=>OnOff(Current().Lights),()=>Apply(Current() with {Lights=!Current().Lights}));

        var reset=Label("Reset",8,y,276,true);
        reset.Padding=new Thickness(0,10);
        reset.Button(()=>{ranges[level]=null;Apply(CardQuality.Preset(level));});
        y+=40;

        if(card.CanPreviewChristmas){
            var preview=Label("",12,y+4,268,true);
            preview.BackgroundColor=Color.FromRgb(48,47,92);
            preview.Padding=new Thickness(0,9);
            preview.Button(()=>{card.ToggleChristmasPreview();Refresh();Open(false);});
            updates.Add(()=>preview.Text=card.PreviewChristmas?"Restore live countdown":"Preview Christmas · 0");
            y+=46;
        }

        opened=()=>ReadFullScreen?.Invoke(real=>{
            if(real==fullScreen)return;
            fullScreen=real;
            Refresh();
            Save();
        });

        // Window changed size: full screen may have started or ended by any way
        // (system button, keys, Esc). Follow it and close settings, same as after its own row.
        showSettings=Open;
        settingsShown=()=>panel.IsVisible;
        windowResized=()=>ReadFullScreen?.Invoke(real=>{
            if(!restored||real==fullScreen)return;
            fullScreen=real;
            Refresh();
            if(SaveWindowChange!=null)SaveWindowChange(Save);else Save();
            Open(false);
        });

        // Panel is as tall as its list, up to room window gives; then list scrolls.
        list.HeightRequest=y+8;
        // Maximum height counts margins too.
        settingsContent=y+10;
        panel.MaximumHeightRequest=settingsContent+panel.Margin.VerticalThickness;

        if(keep)card.Tune(Current());
        Refresh();
    }
}
