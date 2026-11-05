using System.Text;
using TwdSaveEditor.Core.Model;
using TwdSaveEditor.Season.Common.Abstractions;
using TwdSaveEditor.UI.Configuration;
using TwdSaveEditor.UI.Formatting;
using TwdSaveEditor.UI.Model;

namespace TwdSaveEditor.UI.Services;

public class IssueReportService : IDisposable
{
    public const string NewIssueUrl = "https://github.com/adds39939/twd-se/issues/new?template=bug_report.yml";
    public const int MaxUrlLength = 8000;

    private const string LogsParameter = "&logs=";
    private const string DroppedLinesNote = "(earlier lines dropped to fit the URL)";
    private const string EncodedNewLine = "%0A";
    private const string PopupBlockedMessage = "The browser blocked the issue page. Allow pop-ups for this site and try again.";

    private readonly IBrowserDiagnosticsService _diagnostics;
    private readonly SaveEditorService _editor;
    private readonly ISeasonRegistry _registry;
    private readonly AppInfo _appInfo;
    private bool _capturing;

    public IssueReportService(IBrowserDiagnosticsService diagnostics, SaveEditorService editor,
        ISeasonRegistry registry, AppInfo appInfo)
    {
        _diagnostics = diagnostics;
        _editor = editor;
        _registry = registry;
        _appInfo = appInfo;
    }

    public async Task StartCapture()
    {
        if (_capturing)
        {
            return;
        }

        _capturing = true;
        _editor.OnNotification += RecordNotification;
        await _diagnostics.StartCapture();
    }

    private void RecordNotification(string message, string type) => _ = _diagnostics.Record("toast", $"{type}: {message}");

    public async Task Open()
    {
        var url = BuildUrl(await _diagnostics.Collect());
        if (!await _diagnostics.OpenUrl(url))
        {
            _editor.ShowError(PopupBlockedMessage);
        }
    }

    public string BuildUrl(BrowserDiagnostics diagnostics)
    {
        var url = new StringBuilder(NewIssueUrl);
        AppendField(url, "version", _appInfo.Version);
        AppendField(url, "browser", $"{diagnostics.Browser} on {diagnostics.Platform}");
        if (SelectedSeasonName() is { } season)
        {
            AppendField(url, "season", season);
        }

        AppendField(url, "environment", DescribeEnvironment(diagnostics));
        url.Append(LogsParameter).Append(FitLog(diagnostics.Log, MaxUrlLength - url.Length - LogsParameter.Length));
        return url.ToString();
    }

    private static void AppendField(StringBuilder url, string field, string value) =>
        url.Append('&').Append(field).Append('=').Append(Uri.EscapeDataString(value));

    private static string FitLog(string log, int budget)
    {
        var lines = log.Split('\n');
        var kept = new List<string>();
        var note = Uri.EscapeDataString(DroppedLinesNote);
        var length = note.Length + EncodedNewLine.Length;
        for (var i = lines.Length - 1; i >= 0; i--)
        {
            var encoded = Uri.EscapeDataString(lines[i]);
            if (length + encoded.Length + EncodedNewLine.Length > budget)
            {
                break;
            }

            kept.Add(encoded);
            length += encoded.Length + EncodedNewLine.Length;
        }

        if (kept.Count < lines.Length)
        {
            kept.Add(note);
        }

        kept.Reverse();
        return string.Join(EncodedNewLine, kept);
    }

    private string? SelectedSeasonName() => SeasonName(_editor.SelectedSave);

    private string? SeasonName(SaveSlot? save) =>
        save?.DetectedSeasonKey is { } key ? _registry.Get(key)?.Name : null;

    private string DescribeEnvironment(BrowserDiagnostics diagnostics)
    {
        var lines = new List<string>
        {
            $"Display mode: {diagnostics.DisplayMode}",
            $"URL: {diagnostics.Url}",
            $"File System Access API: {(diagnostics.FileSystemAccess ? "supported" : "not supported")}",
            $"Save folder: {DescribeSaveFolder()}",
            $"Saves: {(_editor.Saves.Count == 0 ? "none" : string.Empty)}".TrimEnd(),
        };
        lines.AddRange(_editor.Saves.Select(DescribeSave));
        lines.Add($"Selected save: {_editor.SelectedSave?.FileName ?? "none"}");
        lines.Add($"Language: {diagnostics.Language}");
        lines.Add($"Viewport: {diagnostics.Viewport}");
        lines.Add($"Online: {(diagnostics.Online ? "yes" : "no")}");
        lines.Add($"User agent: {diagnostics.UserAgent}");
        return string.Join('\n', lines);
    }

    private string DescribeSaveFolder()
    {
        if (!_editor.DownloadsChanges)
        {
            return $"{_editor.DirectoryName} (opened)";
        }

        if (_editor.RememberedDirectoryName != null)
        {
            return $"{_editor.RememberedDirectoryName} (remembered, permission not granted)";
        }

        return _editor.Saves.Count > 0 ? "uploaded files" : "none";
    }

    private string DescribeSave(SaveSlot save)
    {
        var summary = SaveSummaries.Summarize(_registry, save);
        var parts = new List<string> { summary.Title, summary.Position, summary.SavedAt ?? string.Empty };
        if (summary.Damaged)
        {
            parts.Add("damaged");
        }

        if (_editor.IsModified(save))
        {
            parts.Add("unsaved changes");
        }

        return $"  {save.FileName}: {string.Join(" · ", parts.Where(part => part.Length > 0))}";
    }

    public void Dispose()
    {
        _editor.OnNotification -= RecordNotification;
    }
}
