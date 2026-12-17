using Forms = System.Windows.Forms;

namespace ReMinder.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu = new();

    public TrayIconService(Action open, Action exit,
        Func<IReadOnlyList<(Guid Id, string Name)>> pending, Action<Guid> confirm)
    {
        _menu.Items.Add("Open ReMinder", null, (_, _) => open());
        var confirmMenu = new Forms.ToolStripMenuItem("Confirm pending");
        _menu.Items.Add(confirmMenu);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Opening += (_, _) =>
        {
            confirmMenu.DropDownItems.Clear();
            foreach (var (id, name) in pending())
                confirmMenu.DropDownItems.Add(name.Replace("&", "&&"), null, (_, _) => confirm(id));
            confirmMenu.Enabled = confirmMenu.DropDownItems.Count > 0;
        };
        _menu.Items.Add("Exit", null, (_, _) => exit());

        _icon = new Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "ReMinder",
            ContextMenuStrip = _menu,
            Visible = true
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) open();
        };
    }

    // Placeholder until Windows Toast notifications (Phase 4)
    public void Notify(string title, string message) =>
        _icon.ShowBalloonTip(5000, title, message, Forms.ToolTipIcon.Info);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
