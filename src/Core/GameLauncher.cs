using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SppModManager.Core;

public static class GameLauncher
{
    public const string ExeName = "sonic_pico_park.exe";
    public const string DataFolderName = "sonic_pico_park_Data";
    public const string SteamAppId = "4304060";

    public static bool IsValidGameFolder(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        var data = Path.Combine(path, DataFolderName);
        return File.Exists(Path.Combine(path, ExeName))
               && Directory.Exists(data)
               && File.Exists(Path.Combine(data, "resources.assets"));
    }

    public static string? Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim().Trim('"'), AppContext.BaseDirectory));
        if (Path.GetFileName(full).Equals(DataFolderName, StringComparison.OrdinalIgnoreCase))
            full = Path.GetDirectoryName(full) ?? full;

        return IsValidGameFolder(full) ? full : null;
    }

    public static string? DetectSteamGame()
    {
        var roots = GetSteamRoots();
        var libraries = new HashSet<string>(roots,
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        foreach (var root in roots)
        {
            var vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf))
                continue;

            var text = File.ReadAllText(vdf);
            foreach (Match match in Regex.Matches(text, "\"path\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase))
            {
                var libPath = match.Groups[1].Value.Replace(@"\\", @"\");
                if (!OperatingSystem.IsWindows())
                    libPath = libPath.Replace('\\', '/');
                libraries.Add(libPath);
            }
        }

        foreach (var lib in libraries)
        {
            var common = Path.Combine(lib, "steamapps", "common");
            if (!Directory.Exists(common))
                continue;

            var direct = Path.Combine(common, "sonic_pico_park");
            if (IsValidGameFolder(direct))
                return direct;

            foreach (var dir in Directory.EnumerateDirectories(common))
                if (IsValidGameFolder(dir))
                    return dir;
        }

        return null;
    }

    private static List<string> GetSteamRoots()
    {
        var roots = new List<string>();
        if (OperatingSystem.IsWindows())
        {
            foreach (var (hive, subKey, valueName) in new[]
                     {
                         (Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath"),
                         (Registry.LocalMachine, @"Software\WOW6432Node\Valve\Steam", "InstallPath"),
                         (Registry.LocalMachine, @"Software\Valve\Steam", "InstallPath")
                     })
            {
                try
                {
                    using var key = hive.OpenSubKey(subKey);
                    if (key?.GetValue(valueName) is string value && Directory.Exists(value))
                        roots.Add(value);
                }
                catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
                {
                    // Registry access is optional. Continue with other Steam roots or manual selection.
                }
            }

            var defaultSteam = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
            if (Directory.Exists(defaultSteam))
                roots.Add(defaultSteam);
        }
        else
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (var candidate in new[]
                     {
                         Path.Combine(home, ".steam", "steam"),
                         Path.Combine(home, ".local", "share", "Steam"),
                         Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam")
                     })
            {
                if (Directory.Exists(candidate))
                    roots.Add(candidate);
            }
        }

        return roots;
    }

    public static bool IsGameRunning()
    {
        var target = Path.GetFileNameWithoutExtension(ExeName);
        var running = false;
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                if (!running && process.ProcessName.Equals(target, StringComparison.OrdinalIgnoreCase))
                    running = true;
            }
        }
        return running;
    }

    public static void RequireClosed()
    {
        if (IsGameRunning())
            throw new InvalidOperationException("Close Sonic Pico Park before modifying game files.");
    }

    public static void Launch(string gameDir)
    {
        if (IsGameRunning())
            return;

        if (OperatingSystem.IsWindows())
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = Path.Combine(gameDir, ExeName),
                WorkingDirectory = gameDir,
                UseShellExecute = true
            });
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "steam",
            Arguments = $"steam://rungameid/{SteamAppId}",
            UseShellExecute = false
        });
    }

    public static void OpenFolder(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            return;
        }

        var info = new ProcessStartInfo { FileName = "xdg-open", UseShellExecute = false };
        info.ArgumentList.Add(path);
        Process.Start(info);
    }
}
