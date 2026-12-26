using System.Diagnostics;
using System.Security.Cryptography;

namespace SppModManager.Updates;

internal static class Installer
{
    internal const string ExeName = "SppModManager.exe";
    private const string Helper = "Installer.exe";
    private const string Backup = "previous.exe";
    private const string Prefix = ".spp-update-";
    internal static string? StartupResult { get; private set; }
    private static string? _session;
    private static string Root => Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    private static string Stage(string id) => Path.Combine(Root, Prefix + id);
    private static string Event(string id, string name) => @"Local\SppModManager-" + id + "-" + name;
    private static bool Same(string? left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("SingleFile", "IL3000",
        Justification = "An empty Location is the intentional guard against updating unpackaged builds.")]
    internal static string CreateStage()
    {
        if (!OperatingSystem.IsWindows() || !Same(Environment.ProcessPath, Path.Combine(Root, ExeName))
            || !string.IsNullOrEmpty(typeof(Installer).Assembly.Location))
            throw new NotSupportedException();
        return Directory.CreateDirectory(Stage(Guid.NewGuid().ToString("N"))).FullName;
    }

    private static Process Start(string file, params string[] args)
    {
        var info = new ProcessStartInfo(file) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(file)! };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new IOException();
    }

    // The running EXE is locked on Windows. Use a copy of the current, trusted
    // manager to wait for exit and perform a same-volume replacement.
    internal static void HandOff(string stage, string hash)
    {
        var id = Path.GetFileName(stage)[Prefix.Length..];
        var helper = Path.Combine(stage, Helper);
        File.Copy(Environment.ProcessPath!, helper);
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, Event(id, "ready"));
        using var consent = new EventWaitHandle(false, EventResetMode.ManualReset, Event(id, "commit"));
        using var child = Start(helper, "--install", Environment.ProcessId.ToString(), id, hash);
        for (var i = 0; i < 150 && !child.HasExited; i++)
        {
            if (!ready.WaitOne(200)) continue;
            consent.Set();
            return;
        }
        throw new IOException();
    }

    internal static bool HandleArguments(string[] args)
    {
        if (args is ["--install", ..])
        {
            try
            {
                if (args is [_, var pid, var id, var hash] && Guid.TryParseExact(id, "N", out _)
                    && int.TryParse(pid, out var parentId) && Same(Path.GetFileName(Root), Prefix + id)
                    && Same(Environment.ProcessPath, Path.Combine(Root, Helper)))
                    Install(parentId, id, hash);
            }
            catch { Environment.ExitCode = 1; }
            return true;
        }
        if (args is [var status, var session] && status is "--updated" or "--rollback"
            && Guid.TryParseExact(session, "N", out _))
        {
            _session = session;
            StartupResult = status;
        }
        return false;
    }

    private static void Install(int parentId, string id, string hash)
    {
        if (!OperatingSystem.IsWindows()) return;
        var folder = Directory.GetParent(Root)!.FullName;
        var target = Path.Combine(folder, ExeName);
        var next = Path.Combine(Root, ExeName);
        var old = Path.Combine(Root, Backup);
        using var parent = Process.GetProcessById(parentId);
        using var ready = EventWaitHandle.OpenExisting(Event(id, "ready"));
        using var consent = EventWaitHandle.OpenExisting(Event(id, "commit"));
        using var started = new EventWaitHandle(false, EventResetMode.ManualReset, Event(id, "started"));
        if (!Same(parent.MainModule?.FileName, target) || Hash(target) != Hash(Environment.ProcessPath!)
            || Hash(next) != hash || File.Exists(old)) return;
        ready.Set();
        if (!consent.WaitOne(15000) || !parent.WaitForExit(60000)) return;

        var replaced = false;
        try
        {
            if (Hash(next) != hash || Hash(target) != Hash(Environment.ProcessPath!)) throw new IOException();
            Replace(next, target, old);
            replaced = true;
            if (Hash(target) != hash) throw new IOException();
            using var child = Start(target, "--updated", id);
            for (var i = 0; i < 300; i++)
            {
                if (started.WaitOne(200)) return;
                if (child.HasExited) throw new IOException();
            }
            // Never terminate a slow application. Keep previous.exe for recovery.
        }
        catch
        {
            if (replaced) Replace(old, target, null);
            using var fallback = Start(target, "--rollback", id);
        }
    }

    private static void Replace(string source, string destination, string? backup)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { File.Replace(source, destination, backup); return; }
            catch (Exception ex) when (attempt < 20 && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(250);
            }
        }
    }

    internal static void WindowOpened()
    {
        if (!OperatingSystem.IsWindows() || _session is not { } id) return;
        if (StartupResult == "--updated")
        {
            try
            {
                using var started = EventWaitHandle.OpenExisting(Event(id, "started"));
                started.Set();
            }
            catch (WaitHandleCannotBeOpenedException) { return; }
        }
        _ = Task.Run(async () =>
        {
            for (int i = 0; i < 20; i++)
            {
                await Task.Delay(500);
                if (Cleanup(Stage(id))) break;
            }
        });
    }

    internal static bool Cleanup(string stage)
    {
        try
        {
            if (!Directory.Exists(stage)) return true;
            if (File.GetAttributes(stage).HasFlag(FileAttributes.ReparsePoint)) return false;
            foreach (var file in new[] { Helper, ExeName, "download.zip", Backup })
                File.Delete(Path.Combine(stage, file));
            Directory.Delete(stage);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
