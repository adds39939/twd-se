using TwdSaveEditor.UI.Model;

namespace TwdSaveEditor.UI.Services;

public interface IBrowserDiagnosticsService
{
    Task StartCapture();

    Task Record(string level, string message);

    Task<BrowserDiagnostics> Collect();

    Task<bool> OpenUrl(string url);
}
