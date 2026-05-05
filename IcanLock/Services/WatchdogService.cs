using System.Diagnostics;
using System.IO;

namespace IcanLock.Services;

/// <summary>
/// Гарантирует что scheduled task IcanLockWatchdog всегда установлена.
/// Если юзер удалил task через schtasks — при следующем старте IcanLock
/// мы её пересоздадим, и через минуту она снова будет нас перезапускать.
/// </summary>
public static class WatchdogService
{
    public static void EnsureInstalled()
    {
        try
        {
            var query = RunSchTasks("/query /tn IcanLockWatchdog");
            if (query.exitCode == 0) return;
        }
        catch { /* fall-through to install */ }

        try
        {
            var watchdogBat = """
                              @echo off
                              tasklist /FI "IMAGENAME eq IcanLock.exe" 2>nul | findstr /I "IcanLock.exe" >nul
                              if errorlevel 1 start "" "C:\ICAN\IcanLock.exe"
                              """;
            Directory.CreateDirectory(@"C:\ICAN");
            File.WriteAllText(@"C:\ICAN\watchdog.bat", watchdogBat);

            RunSchTasks("/create /tn IcanLockWatchdog /tr C:\\ICAN\\watchdog.bat /sc minute /mo 1 /rl limited /f");
            RunSchTasks("/create /tn IcanLockOnLogon /tr C:\\ICAN\\IcanLock.exe /sc onlogon /rl limited /f");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"watchdog: install failed: {ex.Message}");
        }
    }

    private static (int exitCode, string stdout) RunSchTasks(string args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "schtasks.exe",
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var p = Process.Start(psi)!;
        p.WaitForExit(5_000);
        return (p.ExitCode, p.StandardOutput.ReadToEnd());
    }
}
