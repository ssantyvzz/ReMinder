using Forms = System.Windows.Forms;

namespace ReMinder.Services;

public sealed partial class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu = new();
    private readonly System.Drawing.Icon _appIcon = LoadIcon();

    public TrayIconService(Action open, Action exit,
        Func<IReadOnlyList<(Guid Id, string Name)>> pending, Action<Guid> confirm,
        Func<bool> isStartupEnabled, Action toggleStartup, Action openSettings)
    {
        var openItem = _menu.Items.Add(string.Empty, null, (_, _) => open());
        var confirmMenu = new Forms.ToolStripMenuItem();
        _menu.Items.Add(confirmMenu);
        var startup = new Forms.ToolStripMenuItem(string.Empty, null, (_, _) => toggleStartup());
        _menu.Items.Add(startup);
        var settingsItem = _menu.Items.Add(string.Empty, null, (_, _) => openSettings());
        _menu.Items.Add(new Forms.ToolStripSeparator());
        var exitItem = _menu.Items.Add(string.Empty, null, (_, _) => exit());

        void Translate()
        {
            openItem.Text = LocalizationService.Get("Tray_Open");
            confirmMenu.Text = LocalizationService.Get("Tray_Pending");
            startup.Text = LocalizationService.Get("Settings_Startup");
            settingsItem.Text = LocalizationService.Get("Tray_Settings");
            exitItem.Text = LocalizationService.Get("Tray_Exit");
        }
        Translate();

        _menu.Opening += (_, _) =>
        {
            Translate(); // the language may have changed since the last time
            startup.Checked = isStartupEnabled(); // always read from the registry
            confirmMenu.DropDownItems.Clear();
            foreach (var (id, name) in pending())
                confirmMenu.DropDownItems.Add(name.Replace("&", "&&"), null, (_, _) => confirm(id));
            confirmMenu.Enabled = confirmMenu.DropDownItems.Count > 0;
        };

        _icon = new Forms.NotifyIcon
        {
            Icon = _appIcon,
            Text = "ReMinder",
            ContextMenuStrip = _menu,
            Visible = true
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) open();
        };
    }

    private static System.Drawing.Icon LoadIcon()
    {
        var resource = System.Windows.Application.GetResourceStream(
            new Uri("pack://application:,,,/Assets/app.ico"))!;
        using var stream = resource.Stream;
        return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }

    // Fallback for when Windows rejects a toast
    public void Notify(string title, string message) =>
        _icon.ShowBalloonTip(5000, title, message, Forms.ToolTipIcon.Info);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _appIcon.Dispose();
        _badgeIcon?.Dispose();
    }
}
