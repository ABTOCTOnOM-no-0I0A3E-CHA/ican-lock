using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IcanLock.Services;

public sealed class ApiClient
{
    private readonly HttpClient _http;
    private readonly AppConfig _config;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public ApiClient(AppConfig config)
    {
        _config = config;
        _http = new HttpClient
        {
            BaseAddress = new Uri(config.Api.BaseUrl.TrimEnd('/')),
            Timeout = TimeSpan.FromSeconds(15),
        };
        _http.DefaultRequestHeaders.Add("X-Kiosk-Token", config.Api.KioskToken);
    }

    public async Task<List<StudioListItem>> GetStudiosAsync(CancellationToken ct = default)
    {
        var resp = await _http.GetAsync("/api/v1/studios?limit=200", ct);
        resp.EnsureSuccessStatusCode();
        var env = await resp.Content.ReadFromJsonAsync<ApiEnvelope<List<StudioListItem>>>(JsonOptions, ct);
        return env?.Data ?? new();
    }

    public async Task<HostState> GetHostStateAsync(CancellationToken ct = default)
    {
        var url = $"/api/v1/kiosk/host/state?hostName={Uri.EscapeDataString(_config.Pc.HostName)}";
        var resp = await _http.GetAsync(url, ct);
        resp.EnsureSuccessStatusCode();
        var env = await resp.Content.ReadFromJsonAsync<ApiEnvelope<HostState>>(JsonOptions, ct);
        return env!.Data!;
    }

    public async Task<HeartbeatResult> HeartbeatAsync(string lockState, string? rustdeskId, CancellationToken ct = default)
    {
        var body = new HeartbeatRequest
        {
            HostName = _config.Pc.HostName,
            StudioId = _config.Pc.StudioId,
            LockState = lockState,
            RustdeskId = rustdeskId,
        };
        var resp = await _http.PostAsJsonAsync("/api/v1/kiosk/host/heartbeat", body, JsonOptions, ct);
        resp.EnsureSuccessStatusCode();
        var env = await resp.Content.ReadFromJsonAsync<ApiEnvelope<HeartbeatResult>>(JsonOptions, ct);
        return env!.Data ?? new HeartbeatResult();
    }

    public async Task<RedeemPinResult> RedeemPinAsync(string pin, CancellationToken ct = default)
    {
        var body = new { hostName = _config.Pc.HostName, pin };
        var resp = await _http.PostAsJsonAsync("/api/v1/kiosk/host/redeem-pin", body, JsonOptions, ct);
        if ((int)resp.StatusCode is 400 or 404 or 409)
        {
            var err = await resp.Content.ReadFromJsonAsync<ApiEnvelope<object>>(JsonOptions, ct);
            throw new ApiException(err?.Error?.Message ?? "PIN не принят");
        }
        resp.EnsureSuccessStatusCode();
        var env = await resp.Content.ReadFromJsonAsync<ApiEnvelope<RedeemPinResult>>(JsonOptions, ct);
        return env!.Data!;
    }
}

public sealed class ApiException : Exception
{
    public ApiException(string message) : base(message) { }
}

public sealed class ApiEnvelope<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public ApiError? Error { get; set; }
}

public sealed class ApiError
{
    public string? Code { get; set; }
    public string? Message { get; set; }
}

public sealed class StudioListItem
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? City { get; set; }
    public string? Address { get; set; }
}

public sealed class HostState
{
    public bool Registered { get; set; }
    public string LockState { get; set; } = "locked";
    public CurrentBookingDto? CurrentBooking { get; set; }
}

public sealed class CurrentBookingDto
{
    public string Id { get; set; } = "";
    public string BookingNumber { get; set; } = "";
    public DateTime SessionEndsAt { get; set; }
}

public sealed class HeartbeatRequest
{
    public string HostName { get; set; } = "";
    public string? StudioId { get; set; }
    public string? LockState { get; set; }
    public string? RustdeskId { get; set; }
}

public sealed class HeartbeatResult
{
    public string[] Commands { get; set; } = Array.Empty<string>();
    public DateTime? SessionEndsAt { get; set; }
}

public sealed class RedeemPinResult
{
    public string BookingId { get; set; } = "";
    public string BookingNumber { get; set; } = "";
    public DateTime SessionEndsAt { get; set; }
    public int ActualSessionMinutes { get; set; }
}
