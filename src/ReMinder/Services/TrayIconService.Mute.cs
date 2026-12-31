using Forms = System.Windows.Forms;

namespace ReMinder.Services;

public sealed partial class TrayIconService
{
    public void AddMuteMenu(Func<bool> isMuted, Func<bool> isIndefinite, Action<TimeSpan?> mute, Action unmute)
    {
        var root = new Forms.ToolStripMenuItem();
        Forms.ToolStripMenuItem Add(Action click)
        {
            var item = new Forms.ToolStripMenuItem(string.Empty, null, (_, _) => click());
            root.DropDownItems.Add(item);
            return item;
        }

        var half = Add(() => mute(TimeSpan.FromMinutes(30)));
        var one = Add(() => mute(TimeSpan.FromHours(1)));
        var two = Add(() => mute(TimeSpan.FromHours(2)));
        var forever = Add(() => mute(null));
        root.DropDownItems.Add(new Forms.ToolStripSeparator());
        var resume = Add(unmute);
        _menu.Items.Insert(3, root); // right before Settings

        void Refresh()
        {
            root.Text = LocalizationService.Get("Mute_Menu");
            half.Text = LocalizationService.Get("Mute_30m");
            one.Text = LocalizationService.Get("Mute_1h");
            two.Text = LocalizationService.Get("Mute_2h");
            forever.Text = LocalizationService.Get("Mute_UntilResumed");
            resume.Text = LocalizationService.Get("Mute_Resume");
            root.Checked = resume.Enabled = isMuted();
            forever.Checked = isIndefinite();
        }
        Refresh();
        _menu.Opening += (_, _) => Refresh();
    }
}