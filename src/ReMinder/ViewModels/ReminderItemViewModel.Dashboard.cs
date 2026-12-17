using ReMinder.Models;

namespace ReMinder.ViewModels;

public sealed partial class ReminderItemViewModel
{
    private bool _isSnoozed;
    private bool _isPaused;
    private DateTimeOffset _sortKey = DateTimeOffset.MaxValue;

    public bool IsSnoozed { get => _isSnoozed; private set => Set(ref _isSnoozed, value); }
    public bool IsPaused { get => _isPaused; private set => Set(ref _isPaused, value); }
    public DateTimeOffset SortKey { get => _sortKey; private set => Set(ref _sortKey, value); }

    private void UpdateDashboard(ReminderState? state)
    {
        IsPaused = !Config.IsEnabled;
        IsSnoozed = Config.IsEnabled && state?.Status == ReminderStatus.Snoozed;
        // Pending first, then by next trigger, paused last
        SortKey = IsWaiting ? DateTimeOffset.MinValue
            : IsPaused ? DateTimeOffset.MaxValue
            : state?.NextTriggerUtc ?? DateTimeOffset.MaxValue;
    }
}
