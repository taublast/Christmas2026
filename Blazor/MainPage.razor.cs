using Microsoft.JSInterop;
using Microsoft.AspNetCore.Components;

namespace Christmas;

/// <summary>
/// The Blazor host of the shared Christmas app (src/Shared/Samples/Christmas): one drawing surface that fills the browser
/// window (see wwwroot/index.html for the full-height CSS).
/// </summary>
public partial class MainPage
{
    readonly ChristmasPage _content = new();
    readonly Color _background = Color.FromRgb(9, 15, 21);

    [Inject] IJSRuntime JS { get; set; }

    Canvas _canvas;

    sealed class ShaderProgress(IJSInProcessRuntime js) : IProgress<DrawnUi.Add3d.WorldShaderWarmup>
    {
        public void Report(DrawnUi.Add3d.WorldShaderWarmup status)
            =>js.InvokeVoid("shaderProgress",status.Ready,status.Total,status.Complete);
    }

    protected override void OnInitialized()=>((IJSInProcessRuntime)JS).InvokeVoid("cardLoader","scene");

    protected override void OnAfterRender(bool firstRender)
    {
        if(!firstRender||_canvas==null)return;
        var js=(IJSInProcessRuntime)JS;
        var ready=_content.PrepareShaders(new ShaderProgress(js));
        _=WatchWarmup(ready);
        _canvas.WasDrawn+=Drawn;
        _content.StartLoop();

        async Task WatchWarmup(Task warmup)
        {
            try {await warmup;}
            catch(Exception error){
                Console.Error.WriteLine(error);
                _canvas.WasDrawn-=Drawn;
                js.InvokeVoid("cardLoader","failed");
            }
        }

        void Drawn(object sender,SkiaDrawingContext context)
        {
            if(!ready.IsCompletedSuccessfully||_content.Scene.RenderedFrames<2)return;
            _canvas.WasDrawn-=Drawn;
            js.InvokeVoid("add3dLoaderDone");
        }
    }
}