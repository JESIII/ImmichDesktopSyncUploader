using Microsoft.Win32;

namespace ImmichUploader;

/// <summary>
/// Owns the per-user Windows Run entry. The command is `<exe>` plus `--tray`
/// when the user asked to start minimized to the system tray.
/// </summary>
public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "ImmichUploader";
    public const string TrayArgument = "--tray";

    /// <summary>Command line written to the Run key (pure, for tests).</summary>
    public static string BuildCommand(string exePath, bool startMinimized)
        => startMinimized ? $"\"{exePath}\" {TrayArgument}" : $"\"{exePath}\"";

    /// <summary>
    /// Resolve the executable to register. When hosted by dotnet.exe (e.g.
    /// `dotnet ImmichUploader.dll`) the apphost next to the assembly is used
    /// instead of the dotnet host.
    /// </summary>
    public static string ResolveExecutablePath(string? processPath, string baseDirectory)
    {
        if (!string.IsNullOrWhiteSpace(processPath) &&
            !Path.GetFileName(processPath).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
        {
            return processPath;
        }

        var candidate = Path.Combine(baseDirectory, "ImmichUploader.exe");
        if (File.Exists(candidate) || string.IsNullOrWhiteSpace(processPath)) return candidate;
        return processPath!;
    }

    public static string ResolveExecutablePath()
        => ResolveExecutablePath(Environment.ProcessPath, AppContext.BaseDirectory);

    /// <summary>Extract the executable path from a quoted or unquoted command line.</summary>
    public static string? ParseExecutablePath(string? commandLine)
    {
        var value = (commandLine ?? "").Trim();
        if (value.Length == 0) return null;
        if (value[0] == '"')
        {
            var end = value.IndexOf('"', 1);
            return end > 1 ? value.Substring(1, end - 1) : null;
        }
        var space = value.IndexOf(' ');
        return space < 0 ? value : value.Substring(0, space);
    }

    public static bool TryGetCommand(out string? command)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, false);
            command = key?.GetValue(ValueName) as string;
            return !string.IsNullOrWhiteSpace(command);
        }
        catch
        {
            command = null;
            return false;
        }
    }

    public static bool IsEnabled() => TryGetCommand(out _);

    /// <summary>True when the Run entry exists and points at this executable.</summary>
    public static bool IsEnabledForCurrentExecutable()
    {
        if (!TryGetCommand(out var command)) return false;
        var target = ParseExecutablePath(command);
        if (string.IsNullOrWhiteSpace(target)) return false;
        try
        {
            var expected = ResolveExecutablePath();
            return string.Equals(Path.GetFullPath(target), Path.GetFullPath(expected), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static void Apply(bool enabled, bool startMinimized)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (key == null) throw new InvalidOperationException("The Windows Run registry key could not be opened.");
        if (enabled)
        {
            var exe = ResolveExecutablePath();
            key.SetValue(ValueName, BuildCommand(exe, startMinimized));
        }
        else
        {
            if (key.GetValue(ValueName) != null) key.DeleteValue(ValueName, false);
        }
    }
}
