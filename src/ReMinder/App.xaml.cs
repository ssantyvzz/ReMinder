using System.IO;
using System.Windows;
using ReMinder.Services;
using ReMinder.ViewModels;
using ReMinder.Views;

namespace ReMinder;

public partial class App : Application
{
    private SingleInstanceService? _instance;
    private TrayIconService? _tray;
    private MainWindow? _window;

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
            _window = new MainWindow(new MainViewModel(storage));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show($"ReMinder could not start:\n{ex.Message}", "ReMinder",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        _tray = new TrayIconService(ShowMainWindow, ExitApplication);
        _instance.Listen(() => Dispatcher.BeginInvoke(ShowMainWindow));
        _window.Show();
    }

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
        _tray?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }
}
