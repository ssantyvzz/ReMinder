using System.IO;
using System.Windows;
using ReMinder.Models;
using ReMinder.Services;
using ReMinder.ViewModels;
using ReMinder.Views;

namespace ReMinder;

public partial class App : Application
{
    private SingleInstanceService? _instance;
    private TrayIconService? _tray;
    private MainWindow? _window;
    private SchedulerEngine? _scheduler;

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
            _scheduler = new SchedulerEngine(storage);
            var viewModel = new MainViewModel(storage, _scheduler);
            _window = new MainWindow(viewModel);
            _tray = new TrayIconService(ShowMainWindow, ExitApplication,
                () => viewModel.PendingConfirmations, viewModel.Confirmed);

            _scheduler.Ticked += (_, _) => Dispatcher.BeginInvoke(viewModel.RefreshStates);
            _scheduler.ReminderTriggered += (_, args) => Dispatcher.BeginInvoke(() => OnReminderTriggered(args.Reminder));
            _scheduler.Start();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"ReMinder could not start:\n{ex.Message}", "ReMinder",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        _instance.Listen(() => Dispatcher.BeginInvoke(ShowMainWindow));
        _window.Show();
    }

    private void OnReminderTriggered(ReminderConfig reminder) =>
        _tray?.Notify(
            string.IsNullOrWhiteSpace(reminder.Title) ? reminder.Name : reminder.Title,
            string.IsNullOrWhiteSpace(reminder.Message) ? reminder.Name : reminder.Message);

    private void ShowMainWindow() => _window?.BringToFront();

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
        _scheduler?.Dispose();
        _tray?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
