using Forms = System.Windows.Forms;

namespace ReMinder.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu = new();
    private readonly System.Drawing.Icon _appIcon = LoadIcon();

    public TrayIconService(Action open, Action exit,
        Func<IReadOnlyList<(Guid Id, string Name)>> pending, Action<Guid> confirm,
        Func<bool> isStartupEnabled, Action toggleStartup)
    {
        _menu.Items.Add("Open ReMinder", null, (_, _) => open());
        var confirmMenu = new Forms.ToolStripMenuItem("Confirm pending");
        _menu.Items.Add(confirmMenu);
        var startup = new Forms.ToolStripMenuItem("Start with Windows", null, (_, _) => toggleStartup());
        _menu.Items.Add(startup);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Opening += (_, _) =>
        {
            startup.Checked = isStartupEnabled(); // always read from the registry
            confirmMenu.DropDownItems.Clear();
            foreach (var (id, name) in pending())
                confirmMenu.DropDownItems.Add(name.Replace("&", "&&"), null, (_, _) => confirm(id));
            confirmMenu.Enabled = confirmMenu.DropDownItems.Count > 0;
        };
        _menu.Items.Add("Exit", null, (_, _) => exit());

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
    }
}
