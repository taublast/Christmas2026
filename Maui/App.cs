global using Cell = TrackerBlazor.Tracker.Cell;
global using FontWeight = DrawnUi.Draw.FontWeight;
global using SkiaSharp.Views.Maui;
namespace Christmas;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder=MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().ConfigureFonts(f=>{
            f.AddFont("OpenSans-Regular.ttf","FontText");
            f.AddFont("OpenSans-Semibold.ttf","FontTextTitle");
            f.AddFont("Solstice.ttf","ChristmasDigits");
            f.AddFont("greatvibes-GreatVibes-Regular.ttf","ChristmasScript");
        });
        builder.UseDrawnUi(new(){
#if ANDROID
            UseVulkan=true,
#endif
            UseDesktopKeyboard=true,DesktopWindow=new(){Width=1280,Height=800}
        });
        return builder.Build();
    }
}
public sealed class App : Microsoft.Maui.Controls.Application
{
    protected override Window CreateWindow(IActivationState state)
    {
        var page=new ChristmasPage();
        var canvas=new DrawnUi.Views.Canvas {
            Content=page,RenderingMode=RenderingModeType.Accelerated,Gestures=GesturesMode.Enabled
        };
        var root=new Grid{Children={canvas}};
        var host=new ContentPage {
            BackgroundColor=Color.FromArgb("#0D152D"),Content=root
        };
#if IOS && !MACCATALYST
        root.SafeAreaEdges=SafeAreaEdges.None;
        host.BackgroundColor=Colors.Black;
        host.SafeAreaEdges=SafeAreaEdges.None;
#endif
        var window=new Window(host){Title="Christmas 2026"};
#if DEBUG && WINDOWS
        if(Environment.GetEnvironmentVariable("CHRISTMAS_SMOKE")!=null)
            window.X=window.Y=-16000;
#endif
        var ready=page.PrepareNative();
        canvas.Loaded+=async (_,_)=>{
            page.StartLoop();
            try {
                await ready;
#if DEBUG && WINDOWS
                if(Environment.GetEnvironmentVariable("CHRISTMAS_SMOKE") is string path){
                    await page.CheckPlayback(path);
                    Quit();
                }
#endif
            }catch(Exception e){
                System.Diagnostics.Trace.WriteLine(e);
#if DEBUG && WINDOWS
                if(Environment.GetEnvironmentVariable("CHRISTMAS_SMOKE") is string log)File.WriteAllText(log,e.ToString());
#endif
            }
        };
        window.Stopped+=(_,_)=>{
            if(page.Scene.IsPlaying)page.Scene.ToggleShow();
            page.StopLoop();
        };
        window.Resumed+=(_,_)=>page.StartLoop();
        window.Destroying+=(_,_)=>page.StopLoop();
        return window;
    }
}
