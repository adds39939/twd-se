using System.Text.RegularExpressions;
using TwdSaveEditor.Core.Model;
using TwdSaveEditor.Season.Common.Abstractions;
using TwdSaveEditor.UI.Model;

namespace TwdSaveEditor.UI.Formatting;

public static partial class SaveSummaries
{
    public static SaveSummary Summarize(ISeasonRegistry registry, SaveSlot save)
    {
        var season = save.DetectedSeasonKey != null ? registry.Get(save.DetectedSeasonKey) : null;
        var slot = SlotNumber().Match(save.FileName) is { Success: true } match ? $"Slot {match.Groups[1].Value}" : null;
        var title = string.Join(" · ", new[] { season?.Name, slot }.OfType<string>());
        if (save.Metadata == null)
        {
            return new SaveSummary(title, "The save can't be read", null, true);
        }

        if (season is not IResumePointHandler resume)
        {
            return new SaveSummary(title, string.Empty, null, save.EventLogDamaged);
        }

        var state = resume.GetResumeState(save);
        var episode = ResumeLabels.Episode(resume, state.Episode);
        var position = state switch
        {
            { SeasonFinished: true } => "Season finished",
            { CheckpointDamaged: true } => $"{episode} · checkpoint damaged",
            { StartsFromBeginning: true } => $"{episode} · from the beginning",
            _ => $"{episode} · {ResumeLabels.Checkpoint(state.Checkpoint)}",
        };
        return new SaveSummary(title, position, ResumeLabels.Saved(state.SavedAt), state.CheckpointDamaged || save.EventLogDamaged);
    }

    [GeneratedRegex(@"saveslot(\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex SlotNumber();
}
