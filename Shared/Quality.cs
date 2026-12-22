namespace Christmas;

// Developers may tune each preset independently until reload. Only preset index
// is persisted. AutoBudget chooses initial resolution within preset range.
internal sealed record CardQuality(int Base,int Minimum,int Shadows,int Probe,
    int Msaa=0,bool Smaa=false,int Focus=70,int Bloom=40,bool Lights=true,int Snow=90,bool AutoBudget=true,int Lod=75,int LightCount=5)
{
    public const int HighMsaa=0,MsaaStep=2;

    public static string MsaaLabel(int samples)=>samples==0?"Off":samples+"×";

    public float BloomStrength=>Bloom*.01f*.39f;

    public bool Adaptive=>Minimum<Base;

#if CHRISTMAS_NATIVE

    public static bool IsBrowser=>false;

#else

    public static bool IsBrowser=>true;

#endif

#if ANDROID || (IOS && !MACCATALYST)

    public static bool IsMobile=>true;

#elif CHRISTMAS_NATIVE

    public static bool IsMobile=>false;

#else

    public static bool IsMobile {get;}=System.Runtime.InteropServices.JavaScript.JSHost.GlobalThis
        .GetPropertyAsBoolean("christmasMobile");

#endif

#if CHRISTMAS_NATIVE

    public static bool IsMac=>OperatingSystem.IsMacCatalyst()||OperatingSystem.IsMacOS();

#else

    public static bool IsMac {get;}=System.Runtime.InteropServices.JavaScript.JSHost.GlobalThis
        .GetPropertyAsBoolean("christmasMac");

#endif

    public static int DefaultLevel=>IsMobile?1:2;

    public static CardQuality Preset(int level)=>level switch {
        0 when IsMobile=>new(75,25,256,0,Lod:25,LightCount:1),
        // Phone and tablet browsers: more detail and SMAA.
        1 when IsMobile&&IsBrowser=>new(90,25,256,32,Smaa:true,Lod:75,LightCount:2),
        1 when IsMobile=>new(90,25,256,32,Lod:50,LightCount:2),
        0=>new(75,40,256,0,Lod:25),
        1=>new(90,45,256,32,Lod:50),
        3=>new(100,100,1024,128,Msaa:4,Lod:100),
        // High on Mac desktops, app or browser: MSAA x2 and full detail.
        2 when IsMac&&!IsMobile=>new(100,65,512,64,Msaa:2,Smaa:true,Lod:100),
        2 when IsMobile&&IsBrowser=>new(100,65,256,64,Msaa:HighMsaa,Smaa:true,Lod:75),
        // High: SMAA on for desktops, app or browser.
        _=>new(100,65,512,64,Msaa:HighMsaa,Smaa:!IsMobile,Lod:45)
    };
}

sealed partial class Card
{
    public bool DeveloperControls {get;private set;}
    public bool FixedQuery {get;private set;}

    public bool Profiling=>profile;

    public CardQuality Quality {get;private set;}=CardQuality.Preset(CardQuality.DefaultLevel);
    CardQuality applied;

    public void Tune(CardQuality settings)
    {
        if(profile||settings==Quality)return;
        framesInWindow=goodWindows=0;
        windowMs=0;
        if(settings.Base!=Quality.Base||settings.Minimum!=Quality.Minimum||
           settings.Adaptive!=Quality.Adaptive||settings.AutoBudget!=Quality.AutoBudget)
            measuredWidth=0;
        Quality=settings;
        if(!settings.Adaptive)Add3dSettings.RenderScale=settings.Base/100f;
        Update();
    }

    // Apply only changed passes, inside animation callback with GL current.
    void ApplyLighting(World3DGl w)
    {
        if(applied?.Lod!=Quality.Lod)ApplyDetail(w);
        if(applied?.Shadows!=Quality.Shadows)ConfigureSun(w,Quality.Shadows);
        if(applied?.Probe!=Quality.Probe)
            w.SetProbe(Quality.Probe==0?[]:probeIndices,new(1.38f,2,1.63f),8,
                Quality.Probe==0?64:Quality.Probe,1);
        if(applied?.Lights!=Quality.Lights||applied?.LightCount!=Quality.LightCount){
            // Keep warm light on gifts and upper boughs on mobile.
            w.SetPointLights(!Quality.Lights?[]:Quality.LightCount switch {
                1=>[lights[0]],2=>[lights[0],lights[2]],_=>lights
            });
        }
        applied=Quality;
    }

    public string Resolution
    {
        get {
            float scale=Add3dSettings.RenderScale;
            return $"{MathF.Round(measuredWidth*scale)} × {MathF.Round(measuredHeight*scale)}  ·  {scale:P0}";
        }
    }

    public string CanvasSize=>$"{measuredWidth} × {measuredHeight}";
}
