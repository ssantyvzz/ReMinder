using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using ReMinder.Models;
using ReMinder.Services;

namespace ReMinder.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly StorageService _storage;

    private readonly SchedulerEngine _scheduler;

    private readonly StartupManagerService _startup;

    public MainViewModel(StorageService storage, SchedulerEngine scheduler, StartupManagerService startup)
    {
        _startup = startup;
        _storage = storage;
        _scheduler = scheduler;
        Reminders = new(storage.LoadReminders().Select(CreateItem));
        Reminders.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        AddCommand = new RelayCommand(Add);
    }

    // Set by the view, so the view model never creates windows
    public Func<ReminderConfig?, ReminderConfig?> ShowEditor { get; set; } = _ => null;
    public Func<string, bool> Confirm { get; set; } = _ => false;
    public Action<string> ShowError { get; set; } = _ => { };

    public ObservableCollection<ReminderItemViewModel> Reminders { get; }
    public bool IsEmpty => Reminders.Count == 0;
    public ICommand AddCommand { get; }

    private ReminderItemViewModel CreateItem(ReminderConfig config) =>
        new(config, TryUpdate, Edit, Delete, Confirmed);

    public void RefreshStates()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var item in Reminders) item.Refresh(_scheduler.GetState(item.Config.Id), now);
    }

    public bool StartWithWindows
    {
        get => _startup.IsEnabled;
        set
        {
            if (!_startup.TrySetEnabled(value)) ShowError("Could not change the startup setting.");
            OnPropertyChanged();
        }
    }

public void RefreshStartup() => OnPropertyChanged(nameof(StartWithWindows));

    public IReadOnlyList<(Guid Id, string Name)> PendingConfirmations =>
        Reminders.Where(r => r.IsWaiting).Select(r => (r.Config.Id, r.Name)).ToList();

    public void Confirmed(Guid id)
    {
        _scheduler.AcknowledgeReminder(id);
        RefreshStates();
    }

    private void Add()
    {
        if (ShowEditor(null) is not { } config) return;
        if (TrySave(Reminders.Select(r => r.Config).Append(config)))
        {
            Reminders.Add(CreateItem(config));
            RefreshStates();
        }
    }

    private void Edit(ReminderItemViewModel item)
    {
        if (ShowEditor(item.Config) is not { } config || !TryUpdate(config)) return;
        Reminders[Reminders.IndexOf(item)] = CreateItem(config);
        RefreshStates();
    }

    private void Delete(ReminderItemViewModel item)
    {
        if (!Confirm($"Delete \"{item.Name}\"? This cannot be undone.")) return;
        if (!TrySave(Reminders.Where(r => r != item).Select(r => r.Config))) return;
        Reminders.Remove(item);
    }

    private bool TryUpdate(ReminderConfig config) =>
        TrySave(Reminders.Select(r => r.Config.Id == config.Id ? config : r.Config));

    private bool TrySave(IEnumerable<ReminderConfig> items) =>
        Try(() =>
        {
            _storage.SaveReminders(items);
            _scheduler.Reload(); // also removes orphaned states
        });

    private bool Try(Action write)
    {
        try
        {
            write();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError($"Your changes could not be saved:\n{ex.Message}");
            return false;
        }
    }
}
