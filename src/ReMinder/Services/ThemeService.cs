using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ReMinder.Models;
using Windows.UI.ViewManagement;
using Color = System.Windows.Media.Color;

namespace ReMinder.Services;

/// <summary>Theme, Windows accent color and title bar. Use on the UI thread.</summary>
public static class ThemeService
{
    private const string PersonalizeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string DwmKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM";

    private static AppTheme _theme;
    private static ResourceDictionary? _palette;
    private static bool _initialized;

    public static void Apply(AppTheme theme)
    {
        _theme = theme;
        if (!_initialized)
        {
            _initialized = true;
            SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
                new RoutedEventHandler((sender, _) => Decorate((Window)sender)));
        }
        Refresh();
    }

    public static void Shutdown() => SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;

    private static void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e) =>
        Application.Current?.Dispatcher.BeginInvoke(Refresh);

    private static bool IsDark => _theme == AppTheme.Dark ||
        _theme == AppTheme.System && Registry.GetValue(PersonalizeKey, "AppsUseLightTheme", 1) is 0;

    private static void Refresh()
    {
        var app = Application.Current;
        var merged = app.Resources.MergedDictionaries;
        if (_palette is not null) merged.Remove(_palette);
        _palette = null;

        // High contrast colors belong to Windows, so no overrides there
        if (SystemParameters.HighContrast) app.ThemeMode = ThemeMode.System;
        else
        {
            var dark = IsDark;
            app.ThemeMode = dark ? ThemeMode.Dark : ThemeMode.Light;
            _palette = new() { Source = new Uri($"/ReMinder;component/Themes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Relative) };
            AddAccent(_palette, dark);
            merged.Add(_palette); // last one wins over the Fluent dictionary
        }

        // Deferred so it runs after WPF finishes switching the Fluent theme
        app.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            foreach (Window window in app.Windows) Decorate(window);
        });
    }

    private static void AddAccent(ResourceDictionary target, bool dark)
    {
        var background = (Color)ColorConverter.ConvertFromString(dark ? "#2B2B2B" : "#F3F3F3");
        var accent = ReadAccent();
        // Darken (light theme) or lighten (dark theme) until it is readable on the surfaces
        for (var i = 0; i < 20 && Contrast(accent, background) < 4.5; i++)
            accent = Mix(accent, dark ? Colors.White : Colors.Black, 0.08);

        var foreground = TextOn(accent);
        var away = foreground == Colors.White ? Colors.Black : Colors.White;
        var hover = Mix(accent, away, 0.10);
        var pressed = Mix(accent, away, 0.20);

        void Set(Color color, params string[] keys)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            foreach (var key in keys) target[key] = brush;
        }
        Set(accent, "AccentFillColorDefaultBrush", "AccentButtonBackground", "FocusStrokeColorOuterBrush",
            "TextControlFocusedBorderBrush", "ComboBoxBorderBrushFocused", "DatePickerBorderBrushFocused");
        Set(hover, "AccentFillColorSecondaryBrush", "AccentButtonBackgroundPointerOver");
        Set(pressed, "AccentFillColorTertiaryBrush", "AccentButtonBackgroundPressed");
        Set(foreground, "TextOnAccentFillColorPrimaryBrush", "AccentButtonForeground",
            "AccentButtonForegroundPointerOver", "AccentButtonForegroundPressed");
    }

    private static Color ReadAccent()
    {
        try
        {
            var c = new UISettings().GetColorValue(UIColorType.Accent);
            return Color.FromRgb(c.R, c.G, c.B);
        }
        catch (COMException)
        {
            // Registry format is ABGR
            return Registry.GetValue(DwmKey, "AccentColor", null) is int v
                ? Color.FromRgb((byte)v, (byte)(v >> 8), (byte)(v >> 16))
                : Color.FromRgb(0x00, 0x78, 0xD4);
        }
    }

    private static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static double Luminance(Color c)
    {
        static double Linear(byte v) => v <= 10 ? v / 255.0 / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
        return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    }

    private static double Contrast(Color a, Color b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static Color TextOn(Color background) =>
        Contrast(background, Colors.White) >= Contrast(background, Colors.Black) ? Colors.White : Colors.Black;

    private static void Decorate(Window window)
    {
        if (_palette is null) return;
        window.SetResourceReference(Window.BackgroundProperty, "ApplicationBackgroundBrush");
        window.SetResourceReference(Window.ForegroundProperty, "TextFillColorPrimaryBrush");

        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;

        // Same rule as Windows: accent title bars only if the user turned them on
        var useAccent = Registry.GetValue(DwmKey, "ColorPrevalence", 0) is 1;
        var caption = useAccent ? ReadAccent()
            : ((SolidColorBrush)_palette["ApplicationBackgroundBrush"]).Color;

        // Caption and text colors need Windows 11; older versions ignore them
        SetAttribute(handle, 20, IsDark ? 1 : 0);
        SetAttribute(handle, 35, ToColorRef(caption));
        SetAttribute(handle, 36, ToColorRef(TextOn(caption)));
    }

    private static int ToColorRef(Color c) => c.R | c.G << 8 | c.B << 16;

    private static void SetAttribute(IntPtr handle, int attribute, int value) =>
        _ = DwmSetWindowAttribute(handle, attribute, ref value, sizeof(int));

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}