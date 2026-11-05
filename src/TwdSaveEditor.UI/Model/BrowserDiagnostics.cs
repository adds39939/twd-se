namespace TwdSaveEditor.UI.Model;

public sealed record BrowserDiagnostics(
    string Browser,
    string Platform,
    string UserAgent,
    string DisplayMode,
    bool FileSystemAccess,
    string Language,
    string Viewport,
    string Url,
    bool Online,
    string Log);
