using DrawnUi.Wpf;
using System.Windows;
namespace Christmas;
static class Program
{
    [STAThread]
    static int Main()
    {
        var app=new Application();
        Super.UseDrawnUi()
            .ConfigureFonts(f=>f.AddFont("fonts/OpenSans-Regular.ttf","FontText")
                .AddFont("fonts/OpenSans-Semibold.ttf","FontTextTitle")
                .AddFont("fonts/Solstice.ttf","ChristmasDigits")
                .AddFont("fonts/greatvibes-GreatVibes-Regular.ttf","ChristmasScript"))
            .WithSettings(new DrawnUiStartupSettings{
                UseDesktopKeyboard=true
            }).Build();
        using var host=new DrawnUiElement {
            RenderingMode=RenderingModeType.Accelerated
        };
        var night=System.Windows.Media.Color.FromRgb(7,12,27);
        var window=new Window{
            Title="Christmas 2026 - WPF",
            Width=1280,
            Height=800,
            Background=new System.Windows.Media.SolidColorBrush(night),
            Content=host,
            WindowStartupLocation=WindowStartupLocation.CenterScreen
        };
        window.SourceInitialized+=(_,_)=>{
            if(PresentationSource.FromVisual(window)?.CompositionTarget is System.Windows.Interop.HwndTarget target)
                target.BackgroundColor=night;
        };
        ChristmasPage.ReadFullScreen=report=>window.Dispatcher.BeginInvoke(()=>report(window.WindowStyle==WindowStyle.None));
        ChristmasPage.SetFullScreen=on=>window.Dispatcher.BeginInvoke(()=>{
            // Borderless first, so maximized window covers taskbar.
            window.WindowState=WindowState.Normal;
            window.WindowStyle=on?WindowStyle.None:WindowStyle.SingleBorderWindow;
            window.ResizeMode=on?ResizeMode.NoResize:ResizeMode.CanResize;
            if(on)window.WindowState=WindowState.Maximized;
        });
        var page=new ChristmasPage();
        host.Canvas.Content=page;
        var ready=page.PrepareNative();

#if DEBUG

        var smoke=Environment.GetEnvironmentVariable("CHRISTMAS_SMOKE");
        if(smoke!=null){
            window.WindowStartupLocation=WindowStartupLocation.Manual;
            window.Left=-16000;window.ShowActivated=false;window.ShowInTaskbar=false;
            app.DispatcherUnhandledException+=(_,e)=>File.WriteAllText(smoke,e.Exception.ToString());
        }

#endif

        window.Loaded+=async (_,_)=>{
            page.StartLoop();
            page.RestoreWindow();
            try {
                await ready;

#if DEBUG

                if(smoke!=null){
                    await page.CheckPlayback(smoke);
                    window.Close();
                }

#endif
            }catch(Exception e){

#if DEBUG

                if(smoke!=null)File.WriteAllText(smoke,e.ToString());

#endif
                System.Diagnostics.Trace.WriteLine(e);
            }
        };
        window.Closed+=(_,_)=>page.StopLoop();
        return app.Run(window);
    }
}
