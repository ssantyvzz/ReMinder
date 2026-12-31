using System.Runtime.InteropServices;

namespace ReMinder.Services;

public sealed partial class TrayIconService
{
    private System.Drawing.Icon? _badgeIcon;

    /// <summary>Updates the tooltip and the orange dot. Call on the UI thread.</summary>
    public void SetPending(int count, string muteText)
    {
        var text = count == 0 ? "ReMinder" : LocalizationService.Format("Tray_Waiting", count);
        if (muteText.Length > 0) text = $"{text}\n{muteText}";
        if (_icon.Text == text) return;

        _icon.Text = text;
        if (count > 0) _badgeIcon ??= CreateBadgeIcon();
        _icon.Icon = count > 0 ? _badgeIcon : _appIcon;
    }

    private System.Drawing.Icon CreateBadgeIcon()
    {
        using var bitmap = _appIcon.ToBitmap();
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
        {
            var size = bitmap.Width / 2;
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.FillEllipse(System.Drawing.Brushes.Orange, bitmap.Width - size - 1, bitmap.Height - size - 1, size, size);
        }
        var handle = bitmap.GetHicon();
        try
        {
            using var temporary = System.Drawing.Icon.FromHandle(handle);
            return (System.Drawing.Icon)temporary.Clone();
        }
        finally { DestroyIcon(handle); }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
