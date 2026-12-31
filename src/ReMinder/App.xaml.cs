using System.IO;
using System.Windows;
using Microsoft.Toolkit.Uwp.Notifications;
using ReMinder.Models;
using ReMinder.Services;
using ReMinder.ViewModels;
using ReMinder.Views;

namespace ReMinder;

public partial class App : Application
{
    private readonly AudioPlayerService _audio = new();
    private readonly StartupManagerService _startup = new();
    private SingleInstanceService? _instance;
    private TrayIconService? _tray;
    private ToastNotificationService? _toasts;
    private MainWindow? _window;
    private MainViewModel? _viewModel;
    private SchedulerEngine? _scheduler;
    private HistoryService? _history;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            _instance = new SingleInstanceService();
            if (!_instance.IsFirstInstance)
            {
                _instance.SignalFirstInstance();
                Shutdown();
                return;
            }
            var storage = new StorageService();
            storage.Initialize();
            var settings = storage.LoadSettings();
            LocalizationService.Instance.SetLanguage(settings.Language); // before any view exists
            ThemeService.Apply(settings.Theme);
            _history = new HistoryService(storage.DataFolder);
            _scheduler = new SchedulerEngine(storage, _history)
            {
                IsMuted = now => _viewModel?.Settings.IsMuted(now) == true
            };
            _viewModel = new MainViewModel(storage, _scheduler, _startup, settings);
            _window = new MainWindow(_viewModel, storage)
            {
                History = _history,
                TestNotification = reminder => Alert(reminder, isTest: true)
            };
            _tray = new TrayIconService(ShowMainWindow, ExitApplication,
                () => _viewModel.PendingConfirmations, _viewModel.Confirmed,
                () => _viewModel.StartWithWindows,
                () => _viewModel.StartWithWindows = !_viewModel.StartWithWindows,
                OpenSettings);
            _tray.AddMuteMenu(() => _viewModel.IsMuted, () => _viewModel.IsMutedIndefinitely,
                duration => { _viewModel.Mute(duration); _audio.Stop(); }, _viewModel.Unmute);
            _viewModel.MuteExpired += () => _tray.Notify("ReMinder", LocalizationService.Get("Mute_Resumed"));
            _toasts = new ToastNotificationService(
                activation => Dispatcher.BeginInvoke(() => OnToastActivated(activation)));

            _scheduler.Ticked += (_, _) => Dispatcher.BeginInvoke(() =>
            {
                _viewModel.RefreshStates();
                _viewModel.RefreshMute();
                _tray.SetPending(_viewModel.PendingConfirmations.Count, _viewModel.MuteText);
            });
            _scheduler.ReminderCompleted += (_, reminder) =>
                Dispatcher.BeginInvoke(() => _viewModel.RemoveCompleted(reminder));
            _scheduler.ReminderTriggered += (_, args) =>
            {
                if (!args.Muted) Dispatcher.BeginInvoke(() => Alert(args.Reminder));
            };
            _scheduler.Start();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(LocalizationService.Format("App_StartFailed", ex.Message), "ReMinder",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        _instance.Listen(() => Dispatcher.BeginInvoke(ShowMainWindow));

        // When a toast click launched the app, stay in the tray unless the action needs the window
        if (!ToastNotificationManagerCompat.WasCurrentProcessToastActivated()
            && !e.Args.Contains(StartupManagerService.StartupArgument)) _window.Show();
    }

    private void Alert(ReminderConfig reminder, bool isTest = false)
    {
        if (_toasts?.ShowReminderToast(reminder, isTest) != true)
            _tray?.Notify(reminder.Name, string.IsNullOrWhiteSpace(reminder.Message) ? reminder.Name : reminder.Message);
        _audio.Play(reminder.SoundPath);
    }

    private void OnToastActivated(ToastActivation activation)
    {
        _audio.Stop();
        switch (activation.Action)
        {
            case "ack" when !activation.IsTest:
                _viewModel?.Confirmed(activation.Id);
                break;
            case "snooze" when !activation.IsTest:
                _scheduler?.SnoozeReminder(activation.Id.ToString(), TimeSpan.FromMinutes(activation.Minutes));
                break;
            case null:
                if (activation.LaunchUri is not { } uri || !ToastNotificationService.TryOpenUri(uri))
                    ShowMainWindow();
                break;
        }
    }

    private void ShowMainWindow() => _window?.BringToFront();

    private void OpenSettings()
    {
        ShowMainWindow();
        _window?.ShowSettings();
    }

    private void ExitApplication()
    {
        _window?.AllowClose();
        Shutdown();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        _window?.AllowClose(); // never block Windows logoff or shutdown
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ThemeService.Shutdown();
        _scheduler?.Dispose();
        _history?.Dispose();
        _toasts?.Dispose();
        _audio.Dispose();
        _tray?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
