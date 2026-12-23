using System.Diagnostics;
using M=System.Numerics.Matrix4x4;
namespace Christmas;
sealed partial class Card
{
    bool checkDigits,profile,withSound,withCandles,withFire;
    int mask,activeMask=-1,samplesInMode,step;
    int[] probeIndices=[];
    PointLight3D[] lights=[];
    readonly List<(int first,int count,int bit)> profileRanges=[];

    static double Now()=>Stopwatch.GetTimestamp()*1000d/Stopwatch.Frequency;

    double startSample,paintMs,animateMs,beginUpdate;
    int[] modes=[0,128,4,8,16,32,64,1,2,256,512,1024,0,319,318,316,312,304,288,256,0,64,0];
    // Test switches. Browser: query options. Android: adb shell setprop debug.christmas.opts "log=1,play=1,dof=0".
    internal bool AutoPlay;
    // Test runs keep their own baseline: saved settings stay out.
    internal bool Testing;

    void TestOptions(string[] options)
    {
        Testing|=options.Any(o=>o.Contains('='));
        foreach(var o in options){
            if(o.StartsWith("pin=")&&int.TryParse(o[4..],out int pin)){Quality=Quality with {Base=pin,Minimum=pin,AutoBudget=false};FixedQuery=true;}
            if(o.StartsWith("dof=")&&int.TryParse(o[4..],out int dof))Quality=Quality with {Focus=dof};
            if(o=="log=1")LogScale=true;
            if(o.StartsWith("bloom=")&&int.TryParse(o[6..],out int bloom))Quality=Quality with {Bloom=bloom};
            if(o.StartsWith("shadows=")&&int.TryParse(o[8..],out int shadows))Quality=Quality with {Shadows=shadows};
            if(o.StartsWith("probe=")&&int.TryParse(o[6..],out int probe))Quality=Quality with {Probe=probe};
            if(o=="no3d=1")IsVisible=false;
            if(o.StartsWith("dof=")||o.StartsWith("bloom=")||o.StartsWith("shadows=")||o.StartsWith("probe=")||o.StartsWith("smaa="))FixedQuery=true;
            if(o=="smaa=1"||o=="smaa=0")Quality=Quality with {Smaa=o=="smaa=1"};
            if(o=="lights=0")Quality=Quality with {Lights=false};
            if(o.StartsWith("snow=")&&int.TryParse(o[5..],out int snow))Quality=Quality with {Snow=snow};
            if(o.StartsWith("lod=")&&int.TryParse(o[4..],out int lod))Quality=Quality with {Lod=lod};
            if(o=="needles=0")HideNeedles=true;
            // Shadow filter samples: 1, 4, 9 or 16. Unset keeps library default.
            if(o.StartsWith("shadowsamples=")&&int.TryParse(o[14..],out int samples))ShadowSamples=samples;
            if(o=="play=1")AutoPlay=true;
            if(o.StartsWith("shot=")){var v=o[5..].Split(':');ForceSection=int.Parse(v[0]);ForceU=v.Length>1?int.Parse(v[1])*.01f:.5f;}
        }
    }

    void InitProfile()
    {

#if DEBUG

        CanPreviewChristmas=true;

#endif

#if CHRISTMAS_NATIVE

        // Test runs on heads without a system property or query string pass the same option list here.
        if(Environment.GetEnvironmentVariable("CHRISTMAS_OPTS") is string opts)
            TestOptions(opts.Split(',',StringSplitOptions.RemoveEmptyEntries));

        withCandles=withFire=withSound=true;
        previousScale=Add3dSettings.RenderScale;

#if ANDROID

        try{
            using var get=Java.Lang.Runtime.GetRuntime().Exec("getprop debug.christmas.opts");
            using var reader=new System.IO.StreamReader(get.InputStream);
            TestOptions(reader.ReadToEnd().Trim().Split(',',StringSplitOptions.RemoveEmptyEntries));
        }catch{}

#endif

#else

        using var location=System.Runtime.InteropServices.JavaScript.JSHost.GlobalThis.GetPropertyAsJSObject("location");
        var q=location?.GetPropertyAsString("search")??"";
        var options=q.TrimStart('?').Split('&');
        previousScale=Add3dSettings.RenderScale;
        DeveloperControls=!options.Contains("dev=0");
        CanPreviewChristmas=DeveloperControls&&(CanPreviewChristmas||options.Contains("dev=1"));
        FixedQuery=options.Contains("scale=100")||options.Contains("aa=1")||options.Contains("aa=0");
        if(FixedQuery){
            Quality=Quality with {Msaa=options.Contains("aa=1")?4:0};
            if(options.Contains("scale=100")||Quality.Msaa>0)
                Quality=Quality with {Base=100,Minimum=100,AutoBudget=false};
        }
        TestOptions(options);
        checkDigits=options.Contains("digits=1");
        withSound=!options.Contains("sound=0");
        withCandles=!options.Contains("candles=0");
        withFire=withCandles&&!options.Contains("fire=0");
        q=q.Split('&')[0];
        if(q.StartsWith("?profile=")){
            profile=true;
            var list=q[9..].Split(',');
            if(list.All(x=>int.TryParse(x,out _)))modes=list.Select(int.Parse).ToArray();
        }

#endif

    }

    // Measure intervals between paints, including GPU
    // backpressure. Never block for GPU completion or resize on a single hitch.

    float previousScale;
    int measuredWidth,measuredHeight,framesInWindow,settleFrames,goodWindows,slowWindows;
    double lastPaint,windowMs;
    float floor,ceiling,steadyScale;

    float ShotScale()=>CardQuality.IsMobile&&playing&&lastRow/64==2&&steadyScale<=.31f
        ?Math.Max(floor,steadyScale-.05f):steadyScale;

    void FitDisplay(int width,int height)
    {

        Msaa=Quality.Msaa>0;
        MsaaSamples=Quality.Msaa==2?2:4;
        Smaa=Quality.Smaa;
        double now=Now();
        double elapsed=now-lastPaint;
        lastPaint=now;
        if(measuredWidth!=width||measuredHeight!=height){
            bool first=measuredWidth==0;
            measuredWidth=width;
            measuredHeight=height;
            float pixels=(float)width*height;
            ceiling=Quality.Base/100f;
            floor=Quality.Adaptive?Quality.Minimum/100f:ceiling;
            // Pixel budget chooses initial scale only. Both preset bounds remain reachable.
            // Later resizes (full screen, window drag) keep current scale: frame rate lowers it if needed.
            steadyScale=!Quality.Adaptive||!Quality.AutoBudget?ceiling:
                !first?Math.Clamp(steadyScale,floor,ceiling):
                Math.Clamp(MathF.Sqrt((CardQuality.IsMobile?460000:1000000)/pixels),floor,ceiling);
            Add3dSettings.RenderScale=ShotScale();
            settleFrames=CardQuality.IsMobile?8:30;
            framesInWindow=goodWindows=slowWindows=0;
            windowMs=0;
            return;
        }
        if(floor>=ceiling||elapsed<=0||elapsed>200)return;
        // Tree close-up fills screen with overlapping foliage. On constrained phones
        // borrow 5 percentage points for this shot only, staying inside preset range.
        float shot=ShotScale();
        if(shot!=Add3dSettings.RenderScale){
            Add3dSettings.RenderScale=shot;
            framesInWindow=slowWindows=goodWindows=0;windowMs=0;settleFrames=8;
            return;
        }
        if(settleFrames>0){settleFrames--;return;}
        framesInWindow++;
        windowMs+=elapsed;
        if(windowMs<1000)return;
        double fps=framesInWindow*1000/windowMs;
        windowMs=0;
        framesInWindow=0;
        float scale=steadyScale;
        // Leave headroom for camera cuts. Avoid allocating larger targets mid-show.
        if(!CardQuality.IsMobile||scale>=.30f||floor>=.30f)
            goodWindows=fps>=59.8?goodWindows+1:0;
        float next=fps<58.5?Math.Max(floor,scale-(fps<50?.14f:.06f)):
            !playing&&goodWindows>=12?Math.Min(ceiling,scale+.06f):scale;
        if(CardQuality.IsMobile&&floor<.30f&&ceiling>=.30f&&next<.31f){
            // Ignore isolated slow windows around cuts. Recover after sustained headroom.
            slowWindows=fps<35&&shot==scale?slowWindows+1:0;
            if(scale>.30f)next=.30f;
            else if(scale<.30f){
                goodWindows=fps>=43&&(!playing||lastRow/64!=2)?goodWindows+1:0;
                if(goodWindows>=3)next=.30f;
            }else if(slowWindows<3)next=scale;
        }
        if(next==scale)return;
        steadyScale=next;
        Add3dSettings.RenderScale=ShotScale();
        settleFrames=20;
        goodWindows=slowWindows=0;
    }

    static void ConfigureSun(World3DGl w,int size)=>w.SetLighting(new(.5f,.78f,.41f),new(.54f,.63f,.94f),new(.20f,.22f,.43f),
            new(.11f,.065f,.14f),new(.01f,.012f,.04f),size,24,new(0,2,-1));

    void BeginProfile(World3DGl w)
    {
        mask=modes[step];
        if(activeMask!=mask){
            if(activeMask<0||((activeMask^mask)&4)!=0)w.SetProbe((mask&4)==0?probeIndices:[],new(1.38f,2,1.63f),8,64,1);
            if(activeMask<0||((activeMask^mask)&8)!=0)ConfigureSun(w,(mask&8)==0?512:0);
            if(activeMask<0||((activeMask^mask)&16)!=0)w.SetPointLights((mask&16)==0?lights:[]);
            Msaa=(mask&64)!=0;
            Add3dSettings.RenderScale=(mask&1024)==0?1:.65f;
            activeMask=mask;
        }
        beginUpdate=Now();
    }

    void FilterScene(M[] a)
    {
        if((mask&3)!=0){
            var hidden=M.CreateTranslation(0,0,1000);
            foreach(var range in profileRanges)if((mask&range.bit)!=0)Array.Fill(a,hidden,range.first,range.count);
        }
        if(samplesInMode>=12)animateMs+=Now()-beginUpdate;
    }

    void EndProfile(double t)
    {
        if(samplesInMode++==11){startSample=Now();paintMs=animateMs=0;return;}
        if(samplesInMode<13)return;
        paintMs+=Now()-t;
        double elapsed=Now()-startSample;
        if(elapsed<1350)return;
        int count=samplesInMode-12;
        var stats=World.Stats;
        Console.WriteLine(FormattableString.Invariant($"TEST {playing} {mask} {count*1000/elapsed:F2} {paintMs/count:F2} {animateMs/count:F2} {stats.Triangles} {stats.Batches} {stats.ProbeBatches} {stats.ShadowBatches}"));
        samplesInMode=0;
        if(++step==modes.Length){step=0;Console.WriteLine("DONE");}
    }
}
