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
            HorizontalOptions=LayoutOptions.Start,VerticalOptions=LayoutOptions.Fill,
            CornerRadius=2,WidthRequest=4,BackgroundColor=Color.Parse("#FFDC95"),
            FillGradient=new SkiaGradient{Type=GradientType.Linear,StartXRatio=0,EndXRatio=1,
                Colors=[Color.Parse("#DF9049"),Color.Parse("#FFEBB1")]}
        };
        public NativeLoader()
        {
            HorizontalOptions=VerticalOptions=LayoutOptions.Fill;
            BackgroundColor=Color.Parse("#070C1B");
            FillGradient=new SkiaGradient{
                Type=GradientType.Oval,StartXRatio=.5f,StartYRatio=.45f,EndXRatio=1,EndYRatio=1,
                Colors=[Color.Parse("#243855"),Color.Parse("#0D152D"),Color.Parse("#070C1B")]
            };
            this.OnTapped((_,_)=>{});
            void Center(SkiaControl item,double y){
                item.HorizontalOptions=item.VerticalOptions=LayoutOptions.Center;
                item.TranslationY=y;
                Children.Add(item);
            }
            var rays=string.Concat(Enumerable.Range(0,6).Select(i=>
                $"<path transform='rotate({i*60} 50 50)' d='M50 50V5 M40 14l10 10 10-10 M36 24l14 14 14-14'/>"));
            Center(new SkiaSvg{
                WidthRequest=80,HeightRequest=80,InputTransparent=true,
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
                WidthRequest=236,HeightRequest=4,CornerRadius=2,
                BackgroundColor=Color.Parse("#334159"),Children={progress}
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
            void AfterDraw(object sender,SkiaDrawingContext context){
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
        File.WriteAllText(path,$"Tracker {start} -> {live} -> paused {paused} -> {card.AudioPosition}. 3D batches rendered, 6 channel switches, pause and resume passed.");
    }
#endif
}
#endif
