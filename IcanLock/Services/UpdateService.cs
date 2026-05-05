using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using Application = System.Windows.Application;

namespace IcanLock.Services;

/// <summary>
/// Автообновление агента. Раз в 5 минут (и сразу при старте) дёргает
/// https://api.icansoft.ru/downloads/IcanLock.version.txt — если число
/// версии отличается от собственной AssemblyVersion, скачивает свежий
/// IcanLock.exe и перезапускается.
///
/// Перезапуск через bat-скрипт: основной exe не может перезаписать сам
/// себя пока запущен, поэтому пишем в C:\ICAN\update.bat команды
/// "подожди → перенеси .new в .exe → запусти", запускаем его и
/// гасим текущий процесс.
/// </summary>
public sealed class UpdateService
{
    private const string VersionUrl = "https://api.icansoft.ru/downloads/IcanLock.version.txt";
    private const string ExeUrl = "https://api.icansoft.ru/downloads/IcanLock.exe";
    private static readonly TimeSpan Period = TimeSpan.FromMinutes(5);

    private readonly HttpClient _http;
    private readonly System.Threading.Timer _timer;

    public UpdateService()
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        _timer = new System.Threading.Timer(async _ => await CheckOnceAsync(),
            null, TimeSpan.FromSeconds(15), Period);
    }

    /// <summary>
    /// Глобальный флаг: правда если у юзера сейчас активная сессия и
    /// перезапуск IcanLock прервал бы его работу. Выставляется из MainWindow.
    /// </summary>
    public static bool IsSessionActive { get; set; } = false;

    /// <summary>
    /// Принудительная проверка апдейта по запросу из UI (dev-кнопка).
    /// Выполняет тот же check что и timer.
    /// </summary>
    public Task ForceCheckAsync() => CheckOnceAsync();

    private async Task CheckOnceAsync()
    {
        try
        {
            var serverVerStr = (await _http.GetStringAsync(VersionUrl)).Trim();
            var localVer = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
            if (!Version.TryParse(serverVerStr, out var serverVer))
            {
                Debug.WriteLine($"updater: bad server version '{serverVerStr}'");
                return;
            }

            if (serverVer <= localVer)
            {
                Debug.WriteLine($"updater: up-to-date (local={localVer} server={serverVer})");
                return;
            }

            // Если юзер сейчас сидит за ПК — не прерываем его. Попробуем
            // через 5 минут, либо когда сессия закончится и агент вернётся
            // в lock-state (тогда первый же чек выкатит апдейт мгновенно).
            if (IsSessionActive)
            {
                Debug.WriteLine($"updater: pending update {localVer} → {serverVer} (session active)");
                return;
            }

            Debug.WriteLine($"updater: applying update {localVer} → {serverVer}");
            await DownloadAndApplyAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"updater: check failed: {ex.Message}");
        }
    }

    private async Task DownloadAndApplyAsync()
    {
        var exePath = Process.GetCurrentProcess().MainModule!.FileName;
        var dir = Path.GetDirectoryName(exePath)!;
        var newPath = Path.Combine(dir, "IcanLock.new.exe");
        var batPath = Path.Combine(dir, "update.bat");

        // Скачиваем рядом с текущим
        using (var resp = await _http.GetAsync(ExeUrl, HttpCompletionOption.ResponseHeadersRead))
        {
            resp.EnsureSuccessStatusCode();
            await using var src = await resp.Content.ReadAsStreamAsync();
            await using var dst = File.Create(newPath);
            await src.CopyToAsync(dst);
        }

        // Готовим bat который дождётся пока мы выйдем, заменит exe и запустит свежий
        var bat = $"""
                   @echo off
                   timeout /t 2 /nobreak >nul
                   move /y "{newPath}" "{exePath}" >nul
                   start "" "{exePath}"
                   del "{batPath}"
                   """;
        await File.WriteAllTextAsync(batPath, bat);

        // Запускаем bat без окна и сразу выходим — bat перезапустит нас
        var psi = new ProcessStartInfo
        {
            FileName = batPath,
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = dir,
        };
        Process.Start(psi);

        // Выходим жёстко через Environment.Exit, чтобы не сработал
        // MainWindow.Closing (он блокирует обычное закрытие окна для kiosk).
        // bat-скрипт через 2 сек запустит обновлённый exe.
        Environment.Exit(0);
    }
}
