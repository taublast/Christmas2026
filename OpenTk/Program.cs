using DrawnUi.OpenTk;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Common.Input;
using OpenTK.Windowing.Desktop;

namespace Christmas;
static class Program
{
    sealed class WindowContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback callback,object state)
            =>MainThread.BeginInvokeOnMainThread(()=>callback(state));
    }

    static WindowIcon Icon()
    {
        using var bitmap=SKBitmap.Decode(typeof(Program).Assembly.GetManifestResourceStream("Christmas.ico"));
        if(bitmap==null)return null;
        using var rgba=bitmap.Copy(SKColorType.Rgba8888);
        return new WindowIcon(new Image(rgba.Width,rgba.Height,rgba.Bytes));
    }

    sealed class CardWindow(NativeWindowSettings settings,Canvas canvas,ChristmasPage page)
        : DrawnUiWindow(new GameWindowSettings(),settings,canvas)
    {
        protected override void OnUnload()
        {
            // Dispose world on GL thread before DrawnUiWindow releases its context.
            page.StopLoop();
            page.Scene.World?.Dispose();
            canvas.Dispose();
            base.OnUnload();
        }
    }

    [STAThread]
    static void Main()
    {
        // App bundle started from Finder has "/" as current folder: fonts sit beside executable.
        if(OperatingSystem.IsMacOS())Directory.SetCurrentDirectory(AppContext.BaseDirectory);

        Super.UseDrawnUi().ConfigureFonts(f=>f.AddFont("fonts/OpenSans-Regular.ttf","FontText")
            .AddFont("fonts/OpenSans-Semibold.ttf","FontTextTitle")
            .AddFont("fonts/Solstice.ttf","ChristmasDigits")
            .AddFont("fonts/greatvibes-GreatVibes-Regular.ttf","ChristmasScript")).Build();
        var canvas=new Canvas{
            RenderingMode=RenderingModeType.Accelerated,
            UpdateMode=UpdateModeType.Constant,
            Gestures=GesturesMode.Enabled
        };
        var settings=new NativeWindowSettings{
            Title="Christmas 2026 - OpenTK",
            ClientSize=Environment.GetEnvironmentVariable("CHRISTMAS_SIZE") is string size?new(int.Parse(size.Split('x')[0]),int.Parse(size.Split('x')[1])):new(1280,800),
            API=ContextAPI.OpenGL,
            Profile=ContextProfile.Core,
            APIVersion=new Version(3,3),
            // macOS needs forward-compatible core context and takes its icon from app bundle.
            Flags=OperatingSystem.IsMacOS()?OpenTK.Windowing.Common.ContextFlags.ForwardCompatible:OpenTK.Windowing.Common.ContextFlags.Default,
            Icon=OperatingSystem.IsMacOS()?null:Icon()
        };
        CardWindow shown=null;
        ChristmasPage.SetFullScreen=on=>{if(shown!=null)shown.WindowState=on?WindowState.Fullscreen:WindowState.Normal;};
        ChristmasPage.ReadFullScreen=report=>report(shown?.WindowState==WindowState.Fullscreen);
        var page=new ChristmasPage();
        using var window=new CardWindow(settings,canvas,page);
        shown=window;
        canvas.Content=page;
        window.Load+=async ()=>{
            SynchronizationContext.SetSynchronizationContext(new WindowContext());
            page.StartLoop();
            page.RestoreWindow();
            try{
                await page.PrepareNative();
                if(Environment.GetEnvironmentVariable("CHRISTMAS_VSYNC")=="off")window.VSync=OpenTK.Windowing.Common.VSyncMode.Off;
                if(Environment.GetEnvironmentVariable("CHRISTMAS_VSYNC")=="adaptive")window.VSync=OpenTK.Windowing.Common.VSyncMode.Adaptive;
                if(Environment.GetEnvironmentVariable("CHRISTMAS_FINISH")=="1")Card.AfterPaint=OpenTK.Graphics.OpenGL4.GL.Finish;
                if(Environment.GetEnvironmentVariable("CHRISTMAS_SWEEP") is string sweep){await page.Sweep(sweep);window.Close();}
                if(Environment.GetEnvironmentVariable("CHRISTMAS_SMOKE") is string path){
                    await page.CheckPlayback(path);
                    window.Close();
                }
            }catch(Exception e){
                if(Environment.GetEnvironmentVariable("CHRISTMAS_SMOKE") is string path){
                    File.WriteAllText(path,e.ToString());
                    window.Close();
                }
                System.Diagnostics.Trace.WriteLine(e);
            }
        };
        window.Run();
    }
}
