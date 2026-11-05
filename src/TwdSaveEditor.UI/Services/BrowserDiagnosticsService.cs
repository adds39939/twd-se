using Microsoft.JSInterop;
using TwdSaveEditor.UI.Model;

namespace TwdSaveEditor.UI.Services;

public class BrowserDiagnosticsService : IBrowserDiagnosticsService, IAsyncDisposable
{
    private const string ModulePath = "./_content/TwdSaveEditor.UI/js/issueReport.js";

    private readonly Lazy<Task<IJSObjectReference>> _module;

    public BrowserDiagnosticsService(IJSRuntime js)
    {
        _module = new(() => js.InvokeAsync<IJSObjectReference>("import", ModulePath).AsTask());
    }

    public async Task StartCapture() =>
        await (await _module.Value).InvokeVoidAsync("startCapture");

    public async Task Record(string level, string message) =>
        await (await _module.Value).InvokeVoidAsync("record", level, message);

    public async Task<BrowserDiagnostics> Collect() =>
        await (await _module.Value).InvokeAsync<BrowserDiagnostics>("collect");

    public async Task<bool> OpenUrl(string url) =>
        await (await _module.Value).InvokeAsync<bool>("openUrl", url);

    public async ValueTask DisposeAsync()
    {
        if (!_module.IsValueCreated)
        {
            return;
        }

        try
        {
            await (await _module.Value).DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
        }
    }
}
