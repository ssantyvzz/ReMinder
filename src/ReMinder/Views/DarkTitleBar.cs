using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace ReMinder.Views;

internal static class DarkTitleBar
{
    public static void Apply(Window window)
    {
        var enabled = 1; // DWMWA_USE_IMMERSIVE_DARK_MODE = 20
        _ = DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, 20, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
