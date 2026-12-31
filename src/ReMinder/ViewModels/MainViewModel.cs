using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using ReMinder.Models;
using ReMinder.Services;

namespace ReMinder.ViewModels;

public sealed partial class MainViewModel : ViewModelBase
{
    private readonly StorageService _storage;

    private readonly SchedulerEngine _scheduler;

    private readonly StartupManagerService _startup;

    public MainViewModel(StorageService storage, SchedulerEngine scheduler, StartupManagerService startup,
        AppSettings settings)
    {
        Settings = settings;
        _startup = startup;
        _storage = storage;
        _scheduler = scheduler;
        Reminders = new(storage.LoadReminders().Select(CreateItem));
        Reminders.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        AddCommand = new RelayCommand(Add);
        SettingsCommand = new RelayCommand(() => ShowSettings());
        LocalizationService.Instance.LanguageChanged += (_, _) =>
        {
            foreach (var item in Reminders) item.RefreshLanguage();
            RefreshStates();
        };
    }

    // Set by the view, so the view model never creates windows
    public Func<ReminderConfig?, ReminderConfig?> ShowEditor { get; set; } = _ => null;
    public Func<string, bool> Confirm { get; set; } = _ => false;
    public Action<string> ShowError { get; set; } = _ => { };
    public Action ShowSettings { get; set; } = () => { };

    public AppSettings Settings { get; set; }
    public ICommand SettingsCommand { get; }

    public ObservableCollection<ReminderItemViewModel> Reminders { get; }
    public bool IsEmpty => Reminders.Count == 0;
    public ICommand AddCommand { get; }

    private ReminderItemViewModel CreateItem(ReminderConfig config) =>
        new(config, TryToggle, Edit, Delete, Confirmed);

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
            if (!_startup.TrySetEnabled(value)) ShowError(LocalizationService.Get("Error_Startup"));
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
        var index = Reminders.IndexOf(item);
        if (index >= 0) Reminders[index] = CreateItem(config);
        // It fired and was deleted while the editor was open: a new date brings it back
        else if (!ScheduleCalculator.IsExpired(config, DateTimeOffset.UtcNow)
                 && TrySave(Reminders.Select(r => r.Config).Append(config)))
            Reminders.Add(CreateItem(config));
        RefreshStates();
    }

    /// <summary>Drops the card of a finished one-time reminder, unless it was rescheduled meanwhile.</summary>
    public void RemoveCompleted(ReminderConfig completed)
    {
        var key = ScheduleCalculator.GetKey(completed);
        var item = Reminders.FirstOrDefault(r =>
            r.Config.Id == completed.Id && ScheduleCalculator.GetKey(r.Config) == key);
        if (item is not null) Reminders.Remove(item);
    }

    private void Delete(ReminderItemViewModel item)
    {
        if (!Confirm(LocalizationService.Format("Delete_Confirm", item.Name))) return;
        if (!TrySave(Reminders.Where(r => r != item).Select(r => r.Config))) return;
        Reminders.Remove(item);
    }

    public bool SaveData() => TrySave(Reminders.Select(r => r.Config).ToList());

    public bool ReloadData() => Try(() =>
    {
        _scheduler.Reload();
        var configs = _storage.LoadReminders();
        Reminders.Clear();
        foreach (var config in configs) Reminders.Add(CreateItem(config));
        RefreshStates();
    });

    private bool TryToggle(ReminderConfig config)
    {
        if (config.IsEnabled && ScheduleCalculator.IsExpired(config, DateTimeOffset.UtcNow))
        {
            ShowError(LocalizationService.Get("Error_Expired"));
            return false;
        }
        return TryUpdate(config);
    }

    private bool TryUpdate(ReminderConfig config) =>
        TrySave(Reminders.Select(r => r.Config.Id == config.Id ? config : r.Config));

    private bool TrySave(IEnumerable<ReminderConfig> items) =>
        Try(() =>
        {
            _storage.SaveReminders(items);
            _scheduler.Reload(); // also removes orphaned states
        });

    public bool Try(Action write)
    {
        try
        {
            write();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError(LocalizationService.Format("Error_Save", ex.Message));
            return false;
        }
    }
}
