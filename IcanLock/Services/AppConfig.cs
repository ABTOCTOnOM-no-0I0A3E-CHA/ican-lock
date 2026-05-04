using Microsoft.Win32;

namespace IcanLock.Services;

/// <summary>
/// Конфигурация агента. Никаких внешних JSON-файлов — всё либо в коде
/// (фиксированные значения), либо в реестре HKCU\Software\ICAN, либо в
/// переменных окружения (для dev-режима).
///
/// Приоритет:
///   1. ENV vars (ICAN_BASE_URL, ICAN_KIOSK_TOKEN, ICAN_STUDIO_ID) — для разработки
///   2. Реестр HKCU\Software\ICAN
///   3. Compile-time defaults (только для BaseUrl и KioskToken)
/// </summary>
public sealed class AppConfig
{
    private const string DefaultBaseUrl = "https://api.icansoft.ru";

    /*
      KIOSK_SHARED_TOKEN зашит в exe. Понимаем что любой может декомпильнуть
      и достать его — но без знания валидного PIN'а активной брони токен
      бесполезен (heartbeat и список ПК это не security risk).
    */
    private const string DefaultKioskToken =
        "fb05a8fd611dadc6b7b4d67e00878fd23db12e9248e868fa6466427694e610d7";

    private const string RegistryRoot = @"Software\ICAN";

    public ApiConfig Api { get; init; } = new();
    public PcConfig Pc { get; init; } = new();
    public SessionConfig Session { get; init; } = new();
    public BrandingConfig Branding { get; init; } = new();

    public static AppConfig Load()
    {
        var apiBase = Environment.GetEnvironmentVariable("ICAN_BASE_URL")
                      ?? ReadRegistry("BaseUrl")
                      ?? DefaultBaseUrl;
        var token = Environment.GetEnvironmentVariable("ICAN_KIOSK_TOKEN")
                    ?? ReadRegistry("KioskToken")
                    ?? DefaultKioskToken;

        var studioId = Environment.GetEnvironmentVariable("ICAN_STUDIO_ID")
                       ?? ReadRegistry("StudioId")
                       ?? "";

        var hostName = Environment.GetEnvironmentVariable("ICAN_HOST_NAME")
                       ?? ReadRegistry("HostName")
                       ?? Environment.MachineName;

        return new AppConfig
        {
            Api = new ApiConfig { BaseUrl = apiBase, KioskToken = token },
            Pc = new PcConfig { StudioId = studioId, HostName = hostName },
            Session = new SessionConfig(),
            Branding = new BrandingConfig(),
        };
    }

    private static string? ReadRegistry(string name)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryRoot);
            return key?.GetValue(name) as string;
        }
        catch
        {
            return null;
        }
    }
}

public sealed class ApiConfig
{
    public string BaseUrl { get; set; } = "";
    public string KioskToken { get; set; } = "";
}

public sealed class PcConfig
{
    public string StudioId { get; set; } = "";
    public string HostName { get; set; } = "";
}

public sealed class SessionConfig
{
    public int HeartbeatSeconds { get; set; } = 30;
    public int WarningMinutesBeforeEnd { get; set; } = 5;
}

public sealed class BrandingConfig
{
    public string Title { get; set; } = "ICAN";
    public string Subtitle { get; set; } = "Введите 6-значный код доступа";
}
