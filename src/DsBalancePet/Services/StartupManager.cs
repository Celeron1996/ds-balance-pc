using System.IO;
using Microsoft.Win32;

namespace DsBalancePet.Services;

/// <summary>
/// Manages auto-start through the per-user Run registry key (HKCU), so no admin rights are needed.
/// </summary>
public sealed class StartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DsBalancePet";

    public bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return key?.GetValue(ValueName) is string value && !string.IsNullOrWhiteSpace(value);
        }
        catch (Exception)
        {
            return false;
        }
    }

    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true)
            ?? throw new InvalidOperationException("无法打开当前用户的启动项注册表。");
        if (enabled)
        {
            key.SetValue(ValueName, BuildCommand(ResolveExecutablePath()), RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    public static string BuildCommand(string exePath) => $"\"{exePath.Trim().Trim('"')}\" --autostart";

    public static string ResolveExecutablePath()
    {
        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath) &&
            !string.Equals(Path.GetFileNameWithoutExtension(processPath), "dotnet", StringComparison.OrdinalIgnoreCase))
            return processPath!;

        var localAppHost = Path.Combine(AppContext.BaseDirectory, "DsBalancePet.exe");
        return File.Exists(localAppHost) ? localAppHost : (processPath ?? localAppHost);
    }
}
