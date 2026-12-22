namespace Christmas;

sealed partial class Card
{
    static readonly SKTypeface ScrollerFace=Face("BerkshireSwash-Regular.ttf");

#if CHRISTMAS_OPENTK

    internal const string Host="OpenTK";

#elif CHRISTMAS_WPF

    internal const string Host="WPF";

#elif ANDROID

    internal const string Host="MAUI Android";

#elif MACCATALYST

    internal const string Host="MAUI Mac Catalyst";

#elif IOS

    internal const string Host="MAUI iOS";

#elif CHRISTMAS_NATIVE

    internal const string Host="MAUI Windows";

#else

    internal const string Host="Blazor WebAssembly";

#endif

    const string Greeting =
        "Merry Xmas, everyone! Taublast proudly presents .NET SkiaSharp canvas hosting XMAS 2026 3D demo!   "+
        "Featuring new .NET add-ons for audio and 3D to use with C# inside your apps!   "+
        ".NET MAUI, WPF, OpenTK, Blazor, WebAssembly… Desktop, mobile and browser! DEMO CODE in repo!   "+
        " TAP THE CANDLES! Playing 6 TRACKER CHANNELS MIXED IN REAL TIME.   "+
        "Real-time 3D scene shares graphics context between SkiaSharp and Add3D...   "+
        "Alpha versions of OPEN-SOURCE MIT libs coming soon! Merry Christmas to you and your families! LOVE YOU ALL! May all your wishes come true!   ";
    string Greetings;

    // Multiple spaces are timing gaps in motion. Single spaces preserve source mapping across label wraps.
    internal string ScrollerText=>string.Join(" ",Greetings.TrimEnd().Split(' ',StringSplitOptions.RemoveEmptyEntries));

    ScrollingBanner banner;
    SkiaRichLabel lettering;
    double letterScale;

    internal void AnimateScroller()=>banner.SetPlaying(playing);

    internal void AddScroller(ChristmasPage page)
    {
        Greetings="     "+Greeting.ToUpperInvariant()+"     ";
        if(!withCandles)Greetings=Greetings.Replace(" — TAP CANDLES!", "!");
        if(!withSound)Greetings=Greetings.Replace("6 TRACKER CHANNELS MIXED IN REAL TIME","6 TRACKER CHANNELS   /   SILENT PREVIEW");
        // ScreenFun.xaml caches the whole layout as drawing operations.
        // READ SCROLLER provides stationary selectable text.
        lettering=new SkiaRichLabel{
            MarkdownEnabled=false,
            Text=Greetings,
            TypeFace=ScrollerFace,
            MaxLines=1,
            HorizontalOptions=LayoutOptions.Start,
            VerticalOptions=LayoutOptions.Start,
            InputTransparent=true,
            AccessibilityRole=DrawnUi.Models.Aria.RolePresentation,
            TextColor=Color.Parse("#A6DFFF"),
            GradientByLines=true,
            FillGradient=new SkiaGradient{
                Type=GradientType.Linear,
                StartXRatio=0,
                StartYRatio=0,
                EndXRatio=0,
                EndYRatio=1,
                Colors=[Color.Parse("#9DEEFF"),Color.Parse("#7CAFFF"),Color.Parse("#AA83FF"),Color.Parse("#DF99FF")],
                ColorPositions=[.12,.39,.65,.85]
            },
            StrokeColor=Color.Parse("#442180"),
            StrokeWidth=1.35,
            DropShadowColor=Color.Parse("#512BD4"),
            DropShadowSize=3,
            DropShadowOffsetX=1,
            DropShadowOffsetY=3
        };
        banner=new ScrollingBanner{
            Padding=new Thickness(0,2),
            IsBanner=true,
            AutoCache=false,
            Orientation=ScrollOrientation.Horizontal,
            HorizontalOptions=LayoutOptions.Fill,
            VerticalOptions=LayoutOptions.Start,
            InputTransparent=true,
            SkipRendering=true,
            AccessibilityRole=DrawnUi.Models.Aria.RolePresentation,
            Content=new SkiaLayout{
                UseCache=SkiaCacheType.Operations,
                Children={lettering}
            }
        };
        page.Children.Add(banner);
    }

    internal void LayoutScroller(double width,double height,bool portrait)
    {
        double scale=height*1.5*(portrait?.00142:.00176);
        if(scale<=0)return;
        if(scale!=letterScale){
            letterScale=scale;

            lettering.FontSize=42*scale;
            lettering.CharacterSpacing=.8+2.8*scale;
            banner.HeightRequest=72*scale;
            banner.TranslationY=.924*height-25.2*scale-2;
        }

        // Align travel to device pixels at refresh cadence. Animation runs in layout units.
        double density=RenderingScale>0?RenderingScale:1;

#if ANDROID

        // Use rate DrawnUI measured at startup.
        double hz=Super.RefreshRate;

#else

        double hz=Super.GetDisplayRefreshRate(60);

#endif

        if(!double.IsFinite(hz)||hz<=0)hz=60;
        double stride=Math.Max(1,Math.Round((portrait?118.75:171.875)*scale*density/hz));

        // Increase travel in whole pixels per refresh, including on high-density phones.
        double fasterStride=stride+Math.Max(1,Math.Round(stride*.20));
        banner.SetSpeed(fasterStride*hz/density);
    }
}
