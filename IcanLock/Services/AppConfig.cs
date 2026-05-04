namespace IcanLock.Services;

public sealed class AppConfig
{
    public ApiConfig Api { get; set; } = new();
    public PcConfig Pc { get; set; } = new();
    public SessionConfig Session { get; set; } = new();
    public BrandingConfig Branding { get; set; } = new();
}

public sealed class ApiConfig
{
    public string BaseUrl { get; set; } = "https://api.icansoft.ru";
    public string KioskToken { get; set; } = "";
}

public sealed class PcConfig
{
    /* UUID студии — задаётся при установке. */
    public string StudioId { get; set; } = "";

    /* По умолчанию = Environment.MachineName, но можно переопределить. */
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
