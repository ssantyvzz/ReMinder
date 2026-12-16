using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using ReMinder.Models;
using ReMinder.Services;

namespace ReMinder.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly StorageService _storage;

    public MainViewModel(StorageService storage)
    {
        _storage = storage;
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
        new(config, TryUpdate, Edit, Delete);

    private void Add()
    {
        if (ShowEditor(null) is not { } config) return;
        if (TrySave(Reminders.Select(r => r.Config).Append(config)))
            Reminders.Add(CreateItem(config));
    }

    private void Edit(ReminderItemViewModel item)
    {
        if (ShowEditor(item.Config) is { } config && TryUpdate(config))
            Reminders[Reminders.IndexOf(item)] = CreateItem(config);
    }

    private void Delete(ReminderItemViewModel item)
    {
        if (!Confirm($"Delete \"{item.Name}\"? This cannot be undone.")) return;
        var id = item.Config.Id;
        if (!TrySave(Reminders.Where(r => r != item).Select(r => r.Config))) return;
        Reminders.Remove(item);
        Try(() => _storage.SaveStates(_storage.LoadStates().Where(s => s.ReminderId != id)));
    }

    private bool TryUpdate(ReminderConfig config) =>
        TrySave(Reminders.Select(r => r.Config.Id == config.Id ? config : r.Config));

    private bool TrySave(IEnumerable<ReminderConfig> items) =>
        Try(() => _storage.SaveReminders(items));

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
