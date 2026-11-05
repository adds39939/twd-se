using Microsoft.AspNetCore.Components;
using TwdSaveEditor.UI.Configuration;
using TwdSaveEditor.UI.Services;

namespace TwdSaveEditor.UI.Layout;

public partial class MainLayout : IDisposable
{
    [Inject]
    public SaveEditorService Editor { get; set; } = default!;

    [Inject]
    public IssueReportService IssueReports { get; set; } = default!;

    [Inject]
    public AppInfo AppInfo { get; set; } = default!;

    protected override void OnInitialized()
    {
        Editor.StateChanged += OnStateChanged;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            await IssueReports.StartCapture();
        }
    }

    private void OnStateChanged() => InvokeAsync(StateHasChanged);

    private Task ReportIssue() => IssueReports.Open();

    public void Dispose()
    {
        Editor.StateChanged -= OnStateChanged;
    }
}
