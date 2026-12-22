using DrawnUi.Gaming;
namespace Christmas;

public sealed partial class ChristmasPage : DrawnGame
{
    static readonly Color InstrumentGold=Color.FromRgb(255,232,178);
    readonly Card card = new();

    internal Card Scene => card;

    public System.Threading.Tasks.Task<WorldShaderWarmup> PrepareShaders(IProgress<WorldShaderWarmup> progress)
        =>card.WarmUpAsync(progress);

    public ChristmasPage()
    {
        HorizontalOptions=VerticalOptions=LayoutOptions.Fill;
        Children.Add(card);
        card.AddScroller(this);
        var touch=new Touch(card){
            HorizontalOptions=LayoutOptions.Fill,
            VerticalOptions=LayoutOptions.Fill,
            AccessibilityRole=DrawnUi.Models.Aria.RolePresentation
        };
        Children.Add(touch);
        card.CreditsChanged+=(visible,open)=>{
            touch.AccessibilityRole=card.IsPlaying?DrawnUi.Models.Aria.RoleButton:DrawnUi.Models.Aria.RolePresentation;
            touch.AccessibilityLabel=card.IsPlaying?"Pause":null;
            touch.AccessibilityCanInteract=card.IsPlaying;
        };
        AddClock();
        AddCredits();
        Children.Add(fps);

        AddSettings();

#if CHRISTMAS_NATIVE

        card.SkipRendering=true;
        Children.Add(loader);

#endif

    }

    // Production: counter starts hidden; Display FPS in settings shows it.
    public const bool ShowFpsDefault=false;

    // Production: settings leave out Adaptive, Minimum and Maximum resolution. True brings them back for tuning.
    public static readonly bool ResolutionSettings=false;

    public bool ShowFps {get=>fps.IsVisible;set=>fps.IsVisible=value;}

    readonly FpsLabel fps=new(){
        IsVisible=ShowFpsDefault,
        MarkdownEnabled=false,
        MaxLines=1,
        FontSize=12,
        FontFamily="FontTextTitle",
        TextColor=InstrumentGold,
        BackgroundColor=Color.FromRgb(8,13,29).WithAlpha(.62f),
        Padding=new Thickness(7,3),
        Margin=new Thickness(0,0,10,7),
        HorizontalOptions=LayoutOptions.End,
        VerticalOptions=LayoutOptions.End,
        AccessibilityTextSelectable=true
    };

    sealed class FpsLabel : CardLabel
    {
        long nextReading;

        protected override void Draw(DrawingContext context)
        {
            if(Superview!=null&&SelectionLength==0&&Environment.TickCount64>=nextReading){
                nextReading=Environment.TickCount64+250;
                Span<char> buffer=stackalloc char[32];
                "FPS ".AsSpan().CopyTo(buffer);
                if(Superview.FPS.TryFormat(buffer[4..],out int count,"00.0")&&!buffer[..(count+4)].SequenceEqual(Text.AsSpan()))
                    Text=new string(buffer[..(count+4)]);
            }
            base.Draw(context);
        }
    }

    sealed class Touch(Card card) : SkiaShape
    {
        float start,initial;
        bool pinching;
        bool primary;

        public override void OnAccessibilityActivated()
        {
            if(card.IsPlaying)card.ToggleShow();
        }

        public override ISkiaGestureListener ProcessGestures(SkiaGesturesParameters args,GestureEventProcessingInfo info)
        {
            if(args.Type==TouchActionResult.Wheel&&args.Event.Wheel is { IsHorizontal:false } wheel){
                double notch=Superview?.WheelDeltaPerNotch??0;
                card.ZoomBy(Math.Exp(.095*(notch>0?wheel.Delta/notch:Math.Sign(wheel.Delta))));
                return this;
            }
            switch(args.Type)
            {
                case TouchActionResult.Down:
                    // Pointer moves can report no button even during primary drag.
                    primary=IsPrimaryPointer(args);
                    pinching=args.Event.NumberOfTouches>1;
                    start=args.Event.Location.X;
                    initial=card.Turn;
                    break;
                case TouchActionResult.Panning when primary:
                    if(args.Event.Manipulation is {} pinch){
                        pinching=true;
                        card.ZoomBy(1+pinch.Scale);
                    }
                    else if(!pinching&&args.Event.NumberOfTouches<=1)
                        card.Turn=initial+(args.Event.Location.X-start)*4/Math.Max(1,DrawingRect.Width);
                    break;
                case TouchActionResult.Tapped when primary&&!pinching&&IsPrimaryPointer(args):
                    card.Tap(args.Event.Location.X/DrawingRect.Width,args.Event.Location.Y/DrawingRect.Height);
                    break;
            }
            return this;
        }
    }

    public override void GameLoop(float seconds)
    {
        if(IsPaused)return;
        float dt=Math.Clamp(seconds,0,.08f);
        card.Tick(dt);
        UpdateClock(dt);
    }
}

sealed partial class Card : SkiaWorld3D
{
    float clock,burst=20,aspect,orbit;
    public float Turn {get;set;}
    float cameraZoom=1,zoomTarget=1;

    internal void ZoomBy(double factor)
    {
        if(!ShowClock||playing&&lastRow<192||!double.IsFinite(factor))return;
        zoomTarget=(float)Math.Clamp(zoomTarget*Math.Max(.1,factor),.75,1.6);
    }

    public Card()
    {
        HorizontalOptions=VerticalOptions=LayoutOptions.Fill;
        Msaa=true;
        InitProfile();
        PrepareScore();
        Build=CreateScene;
        Frame=Animate;
    }

    public void Tick(float dt)
    {
        orbit+=(Turn-orbit)*(1-MathF.Exp(-13*dt));
        cameraZoom+=(zoomTarget-cameraZoom)*(1-MathF.Exp(-15*dt));
        Music(dt);clock+=dt;burst+=dt;Update();
    }

#if ANDROID && DEBUG

    long nextReport;
    int measuredFrames;

#endif

    internal int RenderedFrames {get; private set;}
    internal static Action AfterPaint;internal static bool LogScale;long logAt;int logFrames;long gapAt;readonly int[] gaps=new int[4];double gapSum,gapSquares;
    internal int Paints;internal long PaintTicks;internal ulong SB,SP,ST;

    protected override void Paint(DrawingContext ctx)
    {
        var r=ctx.Destination;
        if(r.Height<=0||r.Width<=0)return;
        aspect=r.Width/r.Height;
        if(!profile)FitDisplay((int)r.Width,(int)r.Height);
        double t=profile?Now():0;
        long pt=System.Diagnostics.Stopwatch.GetTimestamp();
        base.Paint(ctx);
        AfterPaint?.Invoke();
        PaintTicks+=System.Diagnostics.Stopwatch.GetTimestamp()-pt;
        if(RenderedFrames<2&&World!=null&&World.Stats.Batches>0)RenderedFrames++;
        Paints++;if(World!=null){var st=World.Stats;SB=st.Batches;SP=st.ProbeBatches;ST=st.Triangles;}
        if(AutoPlay&&Paints==180){AutoPlay=false;ToggleShow();}
        if(LogScale&&World!=null){
            long tick=System.Diagnostics.Stopwatch.GetTimestamp();

            // Time between frames, in four bands around one 60 Hz refresh (16.7 ms).
            if(gapAt!=0){
                double ms=(tick-gapAt)*1000.0/System.Diagnostics.Stopwatch.Frequency;
                gaps[ms<14.7?0:ms<18.7?1:ms<30?2:3]++;
                gapSum+=ms;gapSquares+=ms*ms;
            }
            gapAt=tick;
            logFrames++;
            if(logAt==0)logAt=tick;
            else if(tick-logAt>=System.Diagnostics.Stopwatch.Frequency){
                var z=World.Stats;
                string line=FormattableString.Invariant($"SCALE {Add3dSettings.RenderScale:F2} fps {logFrames*(double)System.Diagnostics.Stopwatch.Frequency/(tick-logAt):F1} batches {z.Batches} tris {z.Triangles} shadow {z.ShadowBatches} screen {z.ScreenBatches} planar {z.PlanarBatches} probeFaces {z.ProbeFaces} probeBatches {z.ProbeBatches}");

#if ANDROID

                Android.Util.Log.Info("Christmas",line);

#else

                int n=gaps[0]+gaps[1]+gaps[2]+gaps[3];
                double mean=n>0?gapSum/n:0;
                line+=FormattableString.Invariant($" GAPS short {gaps[0]} even {gaps[1]} late {gaps[2]} verylate {gaps[3]} mean {mean:F1} dev {(n>0?Math.Sqrt(Math.Max(0,gapSquares/n-mean*mean)):0):F1}");
                Array.Clear(gaps);gapSum=gapSquares=0;
                Console.WriteLine(line);

#endif

                logAt=tick;logFrames=0;
            }
        }

#if ANDROID && DEBUG

        measuredFrames++;
        long now=Environment.TickCount64;
        if(now>=nextReport&&World!=null){
            if(nextReport!=0)Android.Util.Log.Info("ChristmasPerf",
                $"row={lastRow} playing={playing} lod={Quality.Lod} scale={Add3dSettings.RenderScale:F2} size={Resolution} batches={World.Stats.Batches} probe={World.Stats.ProbeBatches} triangles={World.Stats.Triangles} fps={measuredFrames*1000d/(now-nextReport+2000):F1} mute={Array.IndexOf(muted,true)}");
            measuredFrames=0;nextReport=now+2000;
        }

#endif

        if(profile)EndProfile(t);

    }

    private partial void CreateScene(World3DGl w);

    private partial void Animate(SkiaWorld3D scene,float elapsed);

}
