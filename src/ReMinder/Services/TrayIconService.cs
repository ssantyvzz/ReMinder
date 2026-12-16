using Forms = System.Windows.Forms;

namespace ReMinder.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu = new();

    public TrayIconService(Action open, Action exit)
    {
        _menu.Items.Add("Abrir ReMinder", null, (_, _) => open());
        _menu.Items.Add(new Forms.ToolStripSeparator());
        _menu.Items.Add("Salir", null, (_, _) => exit());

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

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
