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

            UseDesktopKeyboard=true,
            DesktopWindow=new(){
                Width=1280,
                Height=800
            }
        });
        return builder.Build();
    }
}

public sealed class App : Microsoft.Maui.Controls.Application
{

#if MACCATALYST

    [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.dylib",EntryPoint="objc_msgSend")]
    static extern IntPtr Send(IntPtr receiver,IntPtr selector);

#endif

    protected override Window CreateWindow(IActivationState state)
    {

#if WINDOWS

        Window shown=null;
        ChristmasPage.ReadFullScreen=report=>MainThread.BeginInvokeOnMainThread(()=>report(
            (shown?.Handler?.PlatformView as Microsoft.UI.Xaml.Window)?.AppWindow.Presenter.Kind==Microsoft.UI.Windowing.AppWindowPresenterKind.FullScreen));
        ChristmasPage.SetFullScreen=on=>MainThread.BeginInvokeOnMainThread(()=>(shown?.Handler?.PlatformView as Microsoft.UI.Xaml.Window)?.AppWindow.SetPresenter(
            on?Microsoft.UI.Windowing.AppWindowPresenterKind.FullScreen:Microsoft.UI.Windowing.AppWindowPresenterKind.Default));

#elif ANDROID

        // Hides status and navigation bars. Swipe from edge shows them briefly.
        // Switch reports from drawing thread. Window calls belong to main thread.
        ChristmasPage.SetFullScreen=on=>MainThread.BeginInvokeOnMainThread(()=>{
            var w=Platform.CurrentActivity?.Window;
            if(w==null)return;
            var bars=AndroidX.Core.View.WindowCompat.GetInsetsController(w,w.DecorView);
            bars.SystemBarsBehavior=AndroidX.Core.View.WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
            if(on)bars.Hide(AndroidX.Core.View.WindowInsetsCompat.Type.SystemBars());
            else bars.Show(AndroidX.Core.View.WindowInsetsCompat.Type.SystemBars());
        });

#elif MACCATALYST

        // Green-button full screen of Mac window.
        Foundation.NSObject MacWindow()
        {
            var app=ObjCRuntime.Runtime.GetNSObject(Send(ObjCRuntime.Class.GetHandle("NSApplication"),ObjCRuntime.Selector.GetHandle("sharedApplication")));
            var windows=app?.ValueForKey(new Foundation.NSString("windows")) as Foundation.NSArray;
            return windows==null||windows.Count==0?null:windows.GetItem<Foundation.NSObject>(0);
        }

        bool MacFull(Foundation.NSObject mac)=>mac!=null&&
            (((Foundation.NSNumber)mac.ValueForKey(new Foundation.NSString("styleMask"))).UInt64Value&(1UL<<14))!=0;

        // macOS takes window out of full screen while app quits: that is not user's choice.
        // Report window state only while app is active and not closing, so saved choice survives quit.
        Window shown=null;
        bool closing=false;
        Foundation.NSNotificationCenter.DefaultCenter.AddObserver(new Foundation.NSString("NSApplicationWillTerminateNotification"),_=>closing=true);
        Foundation.NSNotificationCenter.DefaultCenter.AddObserver(UIKit.UIApplication.WillTerminateNotification,_=>closing=true);
        ChristmasPage.ReadFullScreen=report=>MainThread.BeginInvokeOnMainThread(()=>{
            bool live=!closing&&shown?.IsActivated==true;
            Console.WriteLine($"Christmas: window state read, live {live}, full {MacFull(MacWindow())}");
            if(live)report(MacFull(MacWindow()));
        });

        // Quit starts by leaving full screen, before app hears of quit. So a window change is saved
        // only if app still runs a moment later: quitting in full screen starts in full screen next time.
        ChristmasPage.SaveWindowChange=save=>CoreFoundation.DispatchQueue.MainQueue.DispatchAfter(
            new CoreFoundation.DispatchTime(CoreFoundation.DispatchTime.Now,TimeSpan.FromSeconds(2)),()=>{
                Console.WriteLine($"Christmas: window change save, closing {closing}");
                if(!closing)save();
            });
        ChristmasPage.SetFullScreen=on=>MainThread.BeginInvokeOnMainThread(()=>{
            var mac=MacWindow();
            Console.WriteLine($"Christmas: full screen {on} asked, main thread {Foundation.NSThread.IsMain}, window {(mac!=null)}, now full {MacFull(mac)}");
            if(mac!=null&&MacFull(mac)!=on)mac.PerformSelector(new ObjCRuntime.Selector("toggleFullScreen:"),null,0);
        });

#endif

        var page=new ChristmasPage();
        var canvas=new DrawnUi.Views.Canvas {
            Content=page,
            RenderingMode=RenderingModeType.Accelerated,
            Gestures=GesturesMode.Enabled
        };
        var root=new Grid{
            Children={canvas}
        };
        var host=new ContentPage {
            BackgroundColor=Color.FromArgb("#0D152D"),
            Content=root
        };

#if IOS && !MACCATALYST

        root.SafeAreaEdges=SafeAreaEdges.None;
        host.BackgroundColor=Colors.Black;
        host.SafeAreaEdges=SafeAreaEdges.None;

#endif

        var window=new Window(host){
            Title="Christmas 2026 - MAUI"
        };

#if WINDOWS || MACCATALYST

        shown=window;

#endif

#if DEBUG && WINDOWS

        if(Environment.GetEnvironmentVariable("CHRISTMAS_SMOKE")!=null)
            window.X=window.Y=-16000;

#endif

        var ready=page.PrepareNative();
        canvas.Loaded+=async (_,_)=>{
            page.StartLoop();

#if MACCATALYST

            // Mac: full screen asked during launch aborts the app when its transition ends
            // (UIKit: unbalanced state freeze). Ask only once Mac window is key, half a second later, on main thread.
            bool asked=false;

            void Restore()
            {
                if(asked)return;
                var mac=MacWindow();
                if(mac==null||!((Foundation.NSNumber)mac.ValueForKey(new Foundation.NSString("isKeyWindow"))).BoolValue)return;
                asked=true;
                Console.WriteLine($"Christmas: Mac window key, main thread {Foundation.NSThread.IsMain}, restoring saved window state in 500 ms");

                // Short wait on main queue: launch activation still settles when window turns key.
                CoreFoundation.DispatchQueue.MainQueue.DispatchAfter(
                    new CoreFoundation.DispatchTime(CoreFoundation.DispatchTime.Now,TimeSpan.FromMilliseconds(500)),page.RestoreWindow);
            }

            Foundation.NSNotificationCenter.DefaultCenter.AddObserver(new Foundation.NSString("NSWindowDidBecomeKeyNotification"),_=>Restore());
            window.Activated+=(_,_)=>MainThread.BeginInvokeOnMainThread(Restore);
            MainThread.BeginInvokeOnMainThread(Restore);

#else

            page.RestoreWindow();

#endif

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
