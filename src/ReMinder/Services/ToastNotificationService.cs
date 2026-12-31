using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Microsoft.Toolkit.Uwp.Notifications;
using ReMinder.Models;

namespace ReMinder.Services;

public sealed record ToastActivation(string? Action, Guid Id, int Minutes, string? LaunchUri, bool IsTest);

public sealed class ToastNotificationService : IDisposable
{
    private readonly Action<ToastActivation> _activated;

    /// <summary>The callback runs on a background thread.</summary>
    public ToastNotificationService(Action<ToastActivation> activated)
    {
        _activated = activated;
        ToastNotificationManagerCompat.OnActivated += HandleActivated;
    }

    /// <summary>Returns false if Windows rejected the notification.</summary>
    public bool ShowReminderToast(ReminderConfig config, bool isTest = false)
    {
        try
        {
            // Generic arguments are shared by the body and every button
            var builder = new ToastContentBuilder()
                .AddArgument("id", config.Id.ToString())
                .AddText(string.IsNullOrWhiteSpace(config.Title) ? config.Name : config.Title)
                .AddText(string.IsNullOrWhiteSpace(config.Message) ? config.Name : config.Message);

            if (isTest) builder.AddArgument("test", "1");
            if (!string.IsNullOrWhiteSpace(config.LaunchUri)) builder.AddArgument("uri", config.LaunchUri);

            // Toasts do not support .ico files
            if (File.Exists(config.IconPath) &&
                Path.GetExtension(config.IconPath).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg")
                builder.AddAppLogoOverride(new Uri(Path.GetFullPath(config.IconPath)));

            // Silence the Windows chime for "Silent" or when our own sound will replace it
            if (SoundLibraryService.Resolve(config.SoundPath).SilencesWindows)
                builder.AddAudio(new ToastAudio { Silent = true });

            if (config.RequiresManualAck)
                builder.AddButton(new ToastButton()
                    .SetContent(LocalizationService.Get(config.ScheduleType == ScheduleType.OneTime
                        ? "Toast_ConfirmOnce" : "Toast_Confirm"))
                    .AddArgument("action", "ack")
                    .SetBackgroundActivation());

            // A one-time reminder without confirmation is already deleted, so there is nothing to snooze
            if (config.ScheduleType != ScheduleType.OneTime || config.RequiresManualAck)
                builder.AddButton(new ToastButton()
                    .SetContent(LocalizationService.Get("Toast_Snooze"))
                    .AddArgument("action", "snooze")
                    .AddArgument("minutes", 10)
                    .SetBackgroundActivation());

            builder.Show();
            return true;
        }
        catch (Exception ex) // a failed alert must never close the app
        {
            Debug.WriteLine($"Could not show the toast: {ex.Message}");
            return false;
        }
    }

    public static bool TryOpenUri(string uri)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            Debug.WriteLine($"Could not open '{uri}': {ex.Message}");
            return false;
        }
    }

    private void HandleActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        var args = ToastArguments.Parse(e.Argument);
        if (!args.TryGetValue("id", out var text) || !Guid.TryParse(text, out var id)) return;

        var action = args.TryGetValue("action", out var a) ? a : null;
        var uri = args.TryGetValue("uri", out var u) ? u : null;
        var minutes = args.TryGetValue("minutes", out var m) && int.TryParse(m, out var n) ? n : 10;
        _activated(new(action, id, minutes, uri, args.Contains("test")));
    }

    // Uninstall() is deliberately not called: it would wipe the notification history
    public void Dispose() => ToastNotificationManagerCompat.OnActivated -= HandleActivated;
}
