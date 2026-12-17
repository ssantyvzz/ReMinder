using System.Windows;
using ReMinder.Models;

namespace ReMinder.Services;

public static class ThemeService
{
    public static void Apply(AppTheme theme) =>
        Application.Current.ThemeMode = theme switch
        {
            AppTheme.Dark => ThemeMode.Dark,
            AppTheme.Light => ThemeMode.Light,
            _ => ThemeMode.System
        };
}
