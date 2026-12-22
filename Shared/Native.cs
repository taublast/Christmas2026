#if CHRISTMAS_NATIVE
namespace Christmas;

#if (DEBUG && WINDOWS) || CHRISTMAS_OPENTK

sealed partial class Card
{
    internal int AudioPosition=>player.Order*64+player.Row;
}

#endif

public sealed partial class ChristmasPage
{
    readonly NativeLoader loader=new();

    sealed class NativeLoader : SkiaShape
    {
        internal readonly TaskCompletionSource Painted=new(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly CardLabel status=Caption("L O A D I N G",true);
        readonly SkiaShape progress=new(){
            HorizontalOptions=LayoutOptions.Start,
            VerticalOptions=LayoutOptions.Fill,
            CornerRadius=2,
            WidthRequest=4,
            BackgroundColor=Color.Parse("#FFDC95"),
            FillGradient=new SkiaGradient{
                Type=GradientType.Linear,
                StartXRatio=0,
                EndXRatio=1,
                Colors=[Color.Parse("#DF9049"),Color.Parse("#FFEBB1")]
            }
        };

        public NativeLoader()
        {
            HorizontalOptions=VerticalOptions=LayoutOptions.Fill;
            BackgroundColor=Color.Parse("#070C1B");
            FillGradient=new SkiaGradient{
                Type=GradientType.Oval,
                StartXRatio=.5f,
                StartYRatio=.45f,
                EndXRatio=1,
                EndYRatio=1,
                Colors=[Color.Parse("#243855"),Color.Parse("#0D152D"),Color.Parse("#070C1B")]
            };
            this.OnTapped((_,_)=>{});

            void Center(SkiaControl item,double y)
            {
                item.HorizontalOptions=item.VerticalOptions=LayoutOptions.Center;
                item.TranslationY=y;
                Children.Add(item);
            }

            var rays=string.Concat(Enumerable.Range(0,6).Select(i=>
                $"<path transform='rotate({i*60} 50 50)' d='M50 50V5 M40 14l10 10 10-10 M36 24l14 14 14-14'/>"));
            Center(new SkiaSvg{
                WidthRequest=80,
                HeightRequest=80,
                InputTransparent=true,
                SvgString=$"<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 100 100'><g fill='none' stroke='#FFDA91' stroke-width='2.6' stroke-linecap='round'>{rays}</g></svg>"
            },-74);
            var name=Caption("Christmas 2026");
            name.FontFamily="ChristmasScript";
            name.FontSize=46;
            name.MaxLines=1;
            name.DropShadowColor=Color.Parse("#67569A");
            name.DropShadowSize=3;
            Center(name,5);
            status.FontSize=12;
            Center(status,66);
            Center(new SkiaShape{
                WidthRequest=236,
                HeightRequest=4,
                CornerRadius=2,
                BackgroundColor=Color.Parse("#334159"),
                Children={progress}
            },90);
        }

        // SkiaShape paints its own background and bypasses SkiaControl.WasFirstTimeDrawn.
        protected override void Draw(DrawingContext context)
        {
            base.Draw(context);
            Painted.TrySetResult();
        }

        public void Report(WorldShaderWarmup state)
        {
            if(state.Total>0)progress.WidthRequest=Math.Clamp(236d*state.Ready/state.Total,4,236);
        }

        public void Failed()=>status.Text="Couldn’t load Christmas 2026";
    }

    internal async Task PrepareNative()
    {
        try {
            // Let loader draw before scene construction occupies GPU thread.
            await loader.Painted.Task;
            var canvas=Superview;
            var sceneDrawn=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            void AfterDraw(object sender,SkiaDrawingContext context)
            {
                if(card.RenderedFrames>0)sceneDrawn.TrySetResult();
            }

            canvas.WasDrawn+=AfterDraw;
            try {
                var ready=PrepareShaders(new Progress<WorldShaderWarmup>(loader.Report));
                card.SkipRendering=false;
                await ready;
                // Shader warmup also draws canvas frames. Wait for actual 3D batches.
                await sceneDrawn.Task;
            } finally {
                canvas.WasDrawn-=AfterDraw;
            }
            loader.IsVisible=false;
        } catch(Exception e) {
            loader.Failed();
            System.Diagnostics.Trace.WriteLine(e);
            throw;
        }
    }

#if (DEBUG && WINDOWS) || CHRISTMAS_OPENTK

    internal async Task Sweep(string path)
    {
        for(int i=0;i<150&&card.RenderedFrames<2;i++)await Task.Delay(100);
        var u=CardQuality.Preset(3);
        var mode=Environment.GetEnvironmentVariable("CHRISTMAS_SWEEP_MODE")??"";
        CardQuality alt=mode switch {"shadows"=>u with {Shadows=512},"probe"=>u with {Probe=64},"scale"=>u with {Base=90,Minimum=90},
            "msaa"=>u with {Msaa=0},"lod"=>u with {Lod=95},"bloom"=>u with {Bloom=50},_=>u};
        var runs=new List<(string,CardQuality)>{("Ultra",u),("Ultra",u)};
        for(int i=0;i<6;i++){runs.Add((mode+" alt",alt));runs.Add(("Ultra",u));}
        if(mode=="hold")runs=[("Ultra",u),("Ultra",u),("Ultra",u)];
        if(mode=="aa")runs=[("warm",u),("aa4",u),("aa2",u with {Msaa=2}),("aa0",u with {Msaa=0}),("aa4",u),("aa2",u with {Msaa=2}),("aa0",u with {Msaa=0})];
        if(mode=="hold"&&Environment.GetEnvironmentVariable("CHRISTMAS_NO3D")=="1")card.IsVisible=false;
        if(mode=="")runs=[("High",CardQuality.Preset(2)),("Ultra",u),("Ultra same",u),("Ultra MSAA off",u with {Msaa=0}),
            ("Ultra shadows 256",u with {Shadows=256}),("Ultra shadows off",u with {Shadows=0}),("Ultra reflections off",u with {Probe=0}),
            ("Ultra bloom 0",u with {Bloom=0}),("Ultra DoF 0",u with {Focus=0}),("Ultra point lights off",u with {Lights=false}),
            ("Ultra snow 0",u with {Snow=0}),("Ultra LOD 50",u with {Lod=50}),("Ultra resolution 50%",u with {Base=50,Minimum=50}),
            ("Ultra again",u),("Ultra again",u)];
        if(mode=="shots"){
            // Phone Medium preset at fixed full resolution, so adaptive scaling cannot hide per-shot GPU cost.
            var m=new CardQuality(100,100,256,32,Lod:50,LightCount:2,AutoBudget:false);

            async Task<double> Fps()
            {
                await Task.Delay(1500);
                int n=card.Paints;var t=System.Diagnostics.Stopwatch.StartNew();
                await Task.Delay(4000);
                return (card.Paints-n)/t.Elapsed.TotalSeconds;
            }

            void Log(string name,double fps)=>File.AppendAllText(path,System.FormattableString.Invariant($"{name,-26} {fps:0.0} fps  batches {card.SB} tris {card.ST}\n"));

            card.Tune(m);await Fps();
            (int s,float u,string n)[] shots=[(3,0,"idle"),(0,.5f,"s0 mid"),(1,.5f,"s1 mid"),(2,0,"s2 climb 0%"),(2,.25f,"s2 climb 25%"),(2,.5f,"s2 climb 50%"),(2,.75f,"s2 climb 75%"),(2,.98f,"s2 climb 98%"),(3,0,"idle")];
            double worst=1e9;(int s,float u,string n) bad=default;
            foreach(var shot in shots){
                card.ForceSection=shot.s;card.ForceU=shot.u;
                double f=await Fps();Log(shot.n,f);
                if(f<worst){worst=f;bad=shot;}
            }
            card.ForceSection=bad.s;card.ForceU=bad.u;
            (string,CardQuality,bool)[] cuts=[("worst again",m,false),("  DoF 0",m with {Focus=0},false),("  bloom 0",m with {Bloom=0},false),("  shadows off",m with {Shadows=0},false),
                ("  reflections off",m with {Probe=0},false),("  point lights off",m with {Lights=false},false),("  snow 0",m with {Snow=0},false),("  LOD 25",m with {Lod=25},false),
                ("  resolution 50%",m with {Base=50,Minimum=50},false),("  no needles",m,true),("worst again",m,false)];
            foreach(var (name,q,bare) in cuts){
                card.HideNeedles=bare;card.Tune(q);
                Log(bad.n+" "+name,await Fps());
            }
            card.HideNeedles=false;
            return;
        }
        if(mode=="moves"){
            var m=new CardQuality(100,100,256,32,Lod:50,LightCount:2,AutoBudget:false);
            if(Environment.GetEnvironmentVariable("CHRISTMAS_DOF") is string d)m=m with {Focus=int.Parse(d)};
            if(Environment.GetEnvironmentVariable("CHRISTMAS_LEVEL") is string lv)m=CardQuality.Preset(int.Parse(lv)) with {Base=100,Minimum=100,AutoBudget=false};
            if(Environment.GetEnvironmentVariable("CHRISTMAS_LIGHTS")=="0")m=m with {Lights=false};
            card.HideNeedles=Environment.GetEnvironmentVariable("CHRISTMAS_NEEDLES")=="0";
            card.Tune(m);await Task.Delay(3000);
            for(int pass=0;pass<2;pass++)
            foreach(int section in new[]{0,1,2}){
                foreach(bool move in new[]{true}){
                    card.ForceSection=section;card.ForceU=.5f;
                    await Task.Delay(1000);
                    int n=card.Paints;long pk=card.PaintTicks;var t=System.Diagnostics.Stopwatch.StartNew();
                    while(t.Elapsed.TotalSeconds<7.68){
                        if(move)card.ForceU=(float)(t.Elapsed.TotalSeconds/7.68);
                        await Task.Delay(4);
                    }
                    int frames=card.Paints-n;
                    File.AppendAllText(path,System.FormattableString.Invariant($"s{section} {(move?"moving":"frozen")}  {frames/t.Elapsed.TotalSeconds:0.0} fps  paint {(card.PaintTicks-pk)*1000.0/System.Diagnostics.Stopwatch.Frequency/Math.Max(1,frames):0.00} ms  batches {card.SB} tris {card.ST}\n"));
                }
            }
            return;
        }
        if(mode=="features"){
            async Task Step(string name)
            {
                await Task.Delay(2500);
                int n=card.Paints;var t=System.Diagnostics.Stopwatch.StartNew();
                await Task.Delay(5000);
                File.AppendAllText(path,$"{name,-22} {(card.Paints-n)/t.Elapsed.TotalSeconds:0.0} fps\n");
            }

            card.Tune(u);
            await Step("Ultra");await Step("Ultra");
            foreach(var f in Enum.GetValues<DrawnUi.Add3d.WorldFeatures3D>()){
                if((int)f==0)continue;
                card.DisabledFeatures=f;await Step("no "+f);
            }
            card.DisabledFeatures=default;await Step("Ultra");
            card.HideNeedles=true;await Step("no needles");card.HideNeedles=false;
            await Step("Ultra");
            return;
        }
        foreach(var (name,q) in runs){
            card.Tune(q);
            await Task.Delay(2500);
            int n=card.Paints;long pk=card.PaintTicks;var t=System.Diagnostics.Stopwatch.StartNew();
            await Task.Delay(5000);
            File.AppendAllText(path,$"{name,-26} {(card.Paints-n)/t.Elapsed.TotalSeconds:0.0} fps paint={(card.PaintTicks-pk)*1000d/System.Diagnostics.Stopwatch.Frequency/Math.Max(1,card.Paints-n):0.0}ms  {card.Resolution} batches={card.SB} probe={card.SP} tris={card.ST}\n");
        }
    }

    internal async Task CheckPlayback(string path)
    {
        for(int i=0;i<150&&card.RenderedFrames<2;i++)await Task.Delay(100);
        if(card.RenderedFrames<2)throw new Exception("No 3D batches");
        card.ToggleShow();
        int start=card.AudioPosition;
        await Task.Delay(1200);
        int live=card.AudioPosition;
        if(live==start)throw new Exception("Tracker stalled");
        for(int i=0;i<6;i++){
            card.ToggleChannel(i);
            if(!card.ChannelMuted(i))throw new Exception("Mute "+i);
            card.ToggleChannel(i);
            if(card.ChannelMuted(i))throw new Exception("Unmute "+i);
        }
        card.ToggleShow();
        if(card.IsPlaying)throw new Exception("Pause");
        await Task.Delay(150);
        int paused=card.AudioPosition;
        await Task.Delay(400);
        if(card.AudioPosition!=paused)throw new Exception("Tracker still advancing during pause");
        card.ToggleShow();
        await Task.Delay(500);
        if(!card.IsPlaying||card.AudioPosition==paused)throw new Exception("Resume");
        card.ToggleShow();
        string screen="";

        // Full screen changed from outside settings, with settings open: window must follow,
        // settings must close and its Full screen row must show new state.
        if(ChristmasPage.SetFullScreen!=null&&ChristmasPage.ReadFullScreen!=null){
            foreach(bool on in new[]{true,false}){
                MainThread.BeginInvokeOnMainThread(()=>{
                    showSettings(true);
                    ChristmasPage.SetFullScreen(on);
                });
                await Task.Delay(2000);
                var read=new TaskCompletionSource<bool>();
                MainThread.BeginInvokeOnMainThread(()=>ChristmasPage.ReadFullScreen(read.SetResult));
                if(await read.Task!=on)throw new Exception("Full screen state reads "+!on+" after set "+on);
                if(settingsShown())throw new Exception("Settings still open after full screen "+on);
                if(fullScreen!=on)throw new Exception("Full screen row shows "+!on+" after "+on);
            }
            screen=" Full screen on and off read back, settings closed and row followed.";
        }

        File.WriteAllText(path,$"Tracker {start} -> {live} -> paused {paused} -> {card.AudioPosition}. 3D batches rendered, 6 channel switches, pause and resume passed."+screen);
    }

#endif
}
#endif
