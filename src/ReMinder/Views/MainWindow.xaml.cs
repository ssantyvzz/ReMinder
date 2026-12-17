using System.ComponentModel;
using System.Windows;
using Microsoft.Win32;
using ReMinder.Models;
using ReMinder.Services;
using ReMinder.ViewModels;

namespace ReMinder.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly StorageService _storage;
    private bool _allowClose;

    public Action<ReminderConfig> TestNotification { get; set; } = _ => { };

    public MainWindow(MainViewModel viewModel, StorageService storage)
    {
        _viewModel = viewModel;
        _storage = storage;
        InitializeComponent();
        viewModel.ShowSettings = ShowSettings;
        viewModel.ShowEditor = ShowEditor;
        viewModel.Confirm = message => MessageBox.Show(this, message, "ReMinder",
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
        viewModel.ShowError = message => MessageBox.Show(this, message, "ReMinder",
            MessageBoxButton.OK, MessageBoxImage.Error);
        DataContext = viewModel;
        Activated += (_, _) => viewModel.RefreshStartup();
    }

    private ReminderConfig? ShowEditor(ReminderConfig? config)
    {
        using var audio = new AudioPlayerService();
        var editor = new ReminderEditorWindow { Owner = this };
        var viewModel = new ReminderEditorViewModel(config, audio, filter =>
        {
            var dialog = new OpenFileDialog { Filter = filter };
            return dialog.ShowDialog(editor) == true ? dialog.FileName : null;
        }, TestNotification);
        viewModel.Saved += () => editor.DialogResult = true;
        editor.DataContext = viewModel;
        return editor.ShowDialog() == true ? viewModel.Result : null;
    }

    private void TestCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ReminderItemViewModel item })
            TestNotification(item.Config);
    }

    public void ShowSettings()
    {
        if (OwnedWindows.Count > 0) return; // one dialog at a time

        using var settings = new SettingsViewModel(_viewModel, _storage);
        new SettingsWindow { Owner = this, DataContext = settings }.ShowDialog();
    }

    public void AllowClose() => _allowClose = true;

    public void BringToFront()
    {
        Show();
        if (WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(this);
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }
}
