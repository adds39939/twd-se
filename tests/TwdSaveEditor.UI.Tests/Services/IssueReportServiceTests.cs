using FakeItEasy;
using Microsoft.Extensions.Logging.Abstractions;
using TwdSaveEditor.Core.Model;
using TwdSaveEditor.Core.Serialization;
using TwdSaveEditor.Season.Common.Abstractions;
using TwdSaveEditor.UI.Configuration;
using TwdSaveEditor.UI.Model;
using TwdSaveEditor.UI.Services;

namespace TwdSaveEditor.UI.Tests.Services;

public class IssueReportServiceTests
{
    private readonly IBrowserDiagnosticsService _diagnostics = A.Fake<IBrowserDiagnosticsService>();
    private readonly IFileSystemService _fs = A.Fake<IFileSystemService>();
    private readonly ISeasonRegistry _registry = A.Fake<ISeasonRegistry>();
    private readonly SaveEditorService _editor;
    private readonly IssueReportService _service;

    public IssueReportServiceTests()
    {
        var season = A.Fake<ISeasonHandler>();
        A.CallTo(() => season.Name).Returns("Season 2");
        A.CallTo(() => _registry.Get("s2")).Returns(season);
        A.CallTo(() => _registry.Get("unknown")).Returns(null);
        A.CallTo(() => _diagnostics.OpenUrl(A<string>._)).Returns(true);

        _editor = new SaveEditorService(_fs, _registry, A.Fake<ISaveBundleSerializer>(),
            new SaveBackupService(_fs, A.Fake<IBackupFileResolver>()), NullLogger<SaveEditorService>.Instance);
        _service = new IssueReportService(_diagnostics, _editor, _registry, new AppInfo("v1.2.3"));
    }

    private static BrowserDiagnostics Diagnostics(string log = "ready") => new(
        "Chrome 142", "Windows", "Mozilla/5.0 (Windows NT 10.0)", "installed app", true,
        "en-GB", "1920x1080", "https://twd-se.app/", true, log);

    private static SaveSlot Slot(string fileName, string? seasonKey) => new()
    {
        FilePath = fileName,
        FileName = fileName,
        OuterHeader = new MetaStreamHeader(),
        Files = [],
        DetectedSeasonKey = seasonKey,
    };

    private static string? Field(string url, string name)
    {
        var query = url[(url.IndexOf('?') + 1)..];
        return query.Split('&')
            .Select(pair => pair.Split('=', 2))
            .Where(pair => pair[0] == name)
            .Select(pair => Uri.UnescapeDataString(pair[1]))
            .SingleOrDefault();
    }

    [Fact]
    public void BuildUrl_PrefillsTheBugReportTemplate()
    {
        var url = _service.BuildUrl(Diagnostics());

        Assert.StartsWith(IssueReportService.NewIssueUrl, url);
        Assert.Equal("v1.2.3", Field(url, "version"));
        Assert.Equal("Chrome 142 on Windows", Field(url, "browser"));
        Assert.Null(Field(url, "season"));
        Assert.Equal("ready", Field(url, "logs"));
    }

    [Fact]
    public void BuildUrl_DescribesTheBrowserAndTheSaves()
    {
        var selected = Slot("wd2_saveslot1.bundle", "s2");
        var unknown = Slot("wd9_saveslot2.bundle", "unknown");
        _editor.Saves.AddRange([selected, unknown]);
        _editor.SelectedSave = selected;
        _editor.MarkModified(selected);

        var environment = Field(_service.BuildUrl(Diagnostics()), "environment");

        Assert.NotNull(environment);
        var lines = environment.Split('\n');
        Assert.Contains("Display mode: installed app", lines);
        Assert.Contains("URL: https://twd-se.app/", lines);
        Assert.Contains("File System Access API: supported", lines);
        Assert.Contains("Save folder: uploaded files", lines);
        Assert.Contains("  wd2_saveslot1.bundle: Season 2 · Slot 1 · The save can't be read · damaged · unsaved changes", lines);
        Assert.Contains("  wd9_saveslot2.bundle: Slot 2 · The save can't be read · damaged", lines);
        Assert.Contains("Selected save: wd2_saveslot1.bundle", lines);
        Assert.Contains("Language: en-GB", lines);
        Assert.Contains("Viewport: 1920x1080", lines);
        Assert.Contains("Online: yes", lines);
        Assert.Contains("User agent: Mozilla/5.0 (Windows NT 10.0)", lines);
    }

    [Fact]
    public void BuildUrl_PrefillsTheSeasonOfTheSelectedSave()
    {
        var selected = Slot("wd2_saveslot1.bundle", "s2");
        _editor.Saves.Add(selected);
        _editor.SelectedSave = selected;

        Assert.Equal("Season 2", Field(_service.BuildUrl(Diagnostics()), "season"));
    }

    [Fact]
    public async Task BuildUrl_NamesTheOpenedSaveFolder()
    {
        A.CallTo(() => _fs.PickDirectory()).Returns(true);
        A.CallTo(() => _fs.GetDirectoryName()).Returns("The Walking Dead Definitive");
        await _editor.PickDirectory();

        var environment = Field(_service.BuildUrl(Diagnostics()), "environment");

        Assert.Contains("Save folder: The Walking Dead Definitive (opened)", environment!.Split('\n'));
    }

    [Fact]
    public void BuildUrl_KeepsTheLatestLogLinesWithinTheUrlLimit()
    {
        var log = string.Join('\n', Enumerable.Range(0, 1000).Select(i => $"12:00:00.000 info  line {i}"));

        var url = _service.BuildUrl(Diagnostics(log));

        Assert.True(url.Length <= IssueReportService.MaxUrlLength, $"URL is {url.Length} characters");
        var logs = Field(url, "logs")!.Split('\n');
        Assert.StartsWith("(earlier lines dropped", logs[0]);
        Assert.Equal("12:00:00.000 info  line 999", logs[^1]);
        Assert.DoesNotContain("12:00:00.000 info  line 0", logs);
        Assert.True(logs.Length > 50, $"Only {logs.Length} log lines were kept");
    }

    [Fact]
    public async Task StartCapture_RecordsTheMessagesShownToTheUser()
    {
        await _service.StartCapture();
        await _service.StartCapture();

        _editor.ShowError("Couldn't read wd1_saveslot1.bundle");

        A.CallTo(() => _diagnostics.StartCapture()).MustHaveHappenedOnceExactly();
        A.CallTo(() => _diagnostics.Record("toast", "error: Couldn't read wd1_saveslot1.bundle")).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task Open_OpensThePrefilledUrl()
    {
        A.CallTo(() => _diagnostics.Collect()).Returns(Diagnostics("boot"));

        await _service.Open();

        A.CallTo(() => _diagnostics.OpenUrl(A<string>.That.Matches(url => Field(url, "logs") == "boot")))
            .MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task Open_WarnsWhenThePopupIsBlocked()
    {
        A.CallTo(() => _diagnostics.Collect()).Returns(Diagnostics());
        A.CallTo(() => _diagnostics.OpenUrl(A<string>._)).Returns(false);
        var notifications = new List<(string Message, string Type)>();
        _editor.OnNotification += (message, type) => notifications.Add((message, type));

        await _service.Open();

        var notification = Assert.Single(notifications);
        Assert.Equal("error", notification.Type);
        Assert.Contains("pop-ups", notification.Message);
    }
}
