using Microsoft.Win32;
using System.Diagnostics;

namespace KaoyanGuardian.App.Services;

public static class StartupService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "KaoyanGuardian";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
        return !string.IsNullOrWhiteSpace(key?.GetValue(AppName) as string);
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (key is null)
        {
            return;
        }

        if (enabled)
        {
            var exe = Process.GetCurrentProcess().MainModule?.FileName ?? "";
            if (!string.IsNullOrWhiteSpace(exe))
            {
                key.SetValue(AppName, $"\"{exe}\"");
            }
        }
        else
        {
            key.DeleteValue(AppName, false);
        }
    }
}

