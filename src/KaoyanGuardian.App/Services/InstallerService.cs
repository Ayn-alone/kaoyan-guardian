using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace KaoyanGuardian.App.Services;

public static class InstallerService
{
    public static bool RunFirstLaunchSetup(GuardianStore store)
    {
        if (store.GetSetting("install.onboardingShown", "") == "1")
        {
            return false;
        }

        CreateDesktopShortcut();
        OpenExtensionHelpTargets();
        store.SetSetting("install.onboardingShown", "1");
        return true;
    }

    public static void CreateDesktopShortcut()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var exe = Process.GetCurrentProcess().MainModule?.FileName;
        if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
        {
            return;
        }

        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var shortcutPath = Path.Combine(desktop, "Kaoyan Guardian.lnk");
        var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);
        if (shell is null)
        {
            return;
        }

        var shortcut = shell.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
        shortcut?.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { exe });
        shortcut?.GetType().InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { AppContext.BaseDirectory });
        shortcut?.GetType().InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { exe });
        shortcut?.GetType().InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, Array.Empty<object>());
        Marshal.FinalReleaseComObject(shell);
    }

    private static void OpenExtensionHelpTargets()
    {
        var extensionDir = Path.Combine(AppContext.BaseDirectory, "browser-extension");
        if (!Directory.Exists(extensionDir) || !File.Exists(Path.Combine(extensionDir, "manifest.json")))
        {
            return;
        }

        StartShell(extensionDir);
        StartShell("edge://extensions");
    }

    private static void StartShell(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch
        {
        }
    }
}
