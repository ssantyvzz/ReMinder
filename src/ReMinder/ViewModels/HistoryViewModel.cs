using System.Windows.Input;
using System.Windows.Threading;
using ReMinder.Models;
using ReMinder.Services;

namespace ReMinder.ViewModels;

public sealed record HistoryItem(string Glyph, string Color, string Name, string Label, string When);

public sealed class HistoryViewModel : ViewModelBase, IDisposable
{
    private readonly HistoryService _history;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private int _filterIndex; // 0 all, 1 triggered, 2 confirmed, 3 snoozed, 4 missed

    public HistoryViewModel(HistoryService history, Func<bool> confirmClear)
    {
        _history = history;
        ClearCommand = new RelayCommand(() => { if (confirmClear()) _history.Clear(); });
        _history.Changed += OnChanged;
        Refresh();
    }

    public ICommand ClearCommand { get; }
    public IReadOnlyList<HistoryItem> Items { get; private set; } = [];
    public bool HasHistory { get; private set; }
    public bool IsEmpty => Items.Count == 0;
    public string EmptyText => LocalizationService.Get(HasHistory ? "History_EmptyFilter" : "History_Empty");

    public int FilterIndex
    {
        get => _filterIndex;
        set { if (Set(ref _filterIndex, value)) Refresh(); }
    }

    private void OnChanged(object? sender, EventArgs e) => _dispatcher.BeginInvoke(Refresh);

    private void Refresh()
    {
        var all = _history.GetAll();
        HasHistory = all.Count > 0;
        Items = all.Where(Matches).Select(ToItem).ToList();
        OnPropertyChanged(string.Empty); // refreshes every binding
    }

    private bool Matches(HistoryEntry e) => FilterIndex switch
    {
        1 => e.EventType == HistoryEventType.Triggered,
        2 => e.EventType == HistoryEventType.Acknowledged,
        3 => e.EventType == HistoryEventType.Snoozed,
        4 => e.EventType is HistoryEventType.MissedSkipped or HistoryEventType.MissedTriggered,
        _ => true
    };

    private static HistoryItem ToItem(HistoryEntry e)
    {
        var (glyph, color) = e.EventType switch
        {
            HistoryEventType.Acknowledged => ("\uE73E", "#107C10"),
            HistoryEventType.Snoozed => ("\uE823", "#8764B8"),
            HistoryEventType.MissedSkipped => ("\uE893", "#6B6B6B"),
            HistoryEventType.MissedTriggered => ("\uE7BA", "#C25100"),
            _ => ("\uEA8F", "#0067C0")
        };
        var key = e switch
        {
            { IsOneTime: true, EventType: HistoryEventType.Acknowledged } => "Event_AcknowledgedOnce",
            { IsOneTime: true, EventType: HistoryEventType.MissedSkipped } => "Event_MissedDiscarded",
            _ => $"Event_{e.EventType}"
        };
        var label = LocalizationService.Get(key);
        if (!string.IsNullOrEmpty(e.Details)) label = $"{label} {e.Details}";
        if (e.IsOneTime) label = $"{label} • {LocalizationService.Get("Badge_OneTime")}";
        if (e.IsMuted) label = $"{label} • {LocalizationService.Get("Event_Muted")}";
        
return new(glyph, color, e.ReminderName, label, FormatWhen(e.TimestampUtc));
    }

    private static string FormatWhen(DateTimeOffset utc)
    {
        var culture = LocalizationService.Instance.Culture;
        var local = utc.ToLocalTime().DateTime;
        var time = local.ToString("HH:mm", culture);
        var today = DateTime.Today;

        if (local.Date == today) return LocalizationService.Format("History_Today", time);
        if (local.Date == today.AddDays(-1)) return LocalizationService.Format("History_Yesterday", time);
        var date = local.ToString(local.Year == today.Year ? "d MMM" : "d MMM yyyy", culture);
        return $"{date}, {time}";
    }

    public void Dispose() => _history.Changed -= OnChanged;
}
