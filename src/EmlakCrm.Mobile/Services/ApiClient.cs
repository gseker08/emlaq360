using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmlakCrm.Contracts;
using EmlakCrm.Domain;

namespace EmlakCrm.Mobile.Services;

/// <summary>EmlakCrm.Api uç noktalarına erişim. Yeni ekranlar geldikçe yöntemler buraya eklenir.</summary>
public interface IApiClient
{
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<TodayResponse> GetTodayAsync(CancellationToken ct = default);
    Task<List<CustomerResponse>> GetCustomersAsync(string? search = null, CustomerStatus? status = null, CancellationToken ct = default);
    Task<List<PropertyResponse>> GetPropertiesAsync(PropertyStatus? status = null, CancellationToken ct = default);
}

public class ApiClient(HttpClient http, IApiSettings settings) : IApiClient
{
    /// <summary>API ile aynı biçim: camelCase alanlar, enum'lar metin olarak.</summary>
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct = default) =>
        SendAsync<AuthResponse>(HttpMethod.Post, "auth/login", request, ct);

    public Task<TodayResponse> GetTodayAsync(CancellationToken ct = default) =>
        SendAsync<TodayResponse>(HttpMethod.Get, "today", null, ct);

    public Task<List<CustomerResponse>> GetCustomersAsync(string? search = null, CustomerStatus? status = null, CancellationToken ct = default) =>
        SendAsync<List<CustomerResponse>>(HttpMethod.Get, "customers" + Query(("search", search), ("status", status?.ToString())), null, ct);

    public Task<List<PropertyResponse>> GetPropertiesAsync(PropertyStatus? status = null, CancellationToken ct = default) =>
        SendAsync<List<PropertyResponse>>(HttpMethod.Get, "properties" + Query(("status", status?.ToString())), null, ct);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        // Sunucu adresi çalışma anında değişebildiği için HttpClient.BaseAddress yerine her istekte mutlak adres kurulur.
        using var request = new HttpRequestMessage(method, new Uri(settings.BaseAddress, path));
        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType(), options: JsonOptions);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException(null, $"Sunucuya bağlanılamadı ({settings.BaseAddress.Authority}).", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new ApiException(null, "Sunucu zamanında yanıt vermedi.", ex);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw new ApiException(response.StatusCode, await ReadErrorAsync(response, ct));

            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct)
                   ?? throw new ApiException(response.StatusCode, "Sunucudan boş yanıt geldi.");
        }
    }

    /// <summary>API hataları <c>{ message }</c> ya da doğrulama için ProblemDetails (<c>title</c>, <c>errors</c>) döner.</summary>
    internal static async Task<string> ReadErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.StatusCode == HttpStatusCode.Unauthorized && response.RequestMessage?.Headers.Authorization is not null)
            return "Oturumun süresi doldu. Lütfen yeniden giriş yapın.";

        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            if (root.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
                return message.GetString()!;
            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                var first = errors.EnumerateObject()
                    .SelectMany(e => e.Value.EnumerateArray())
                    .Select(e => e.GetString())
                    .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
                if (first is not null) return first;
            }
        }
        catch (JsonException)
        {
            // Gövde JSON değilse aşağıdaki genel mesaja düş.
        }

        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Giriş bilgileri hatalı.",
            HttpStatusCode.Forbidden => "Bu işlem için yetkiniz yok.",
            HttpStatusCode.NotFound => "Kayıt bulunamadı.",
            >= HttpStatusCode.InternalServerError => "Sunucuda bir hata oluştu. Lütfen daha sonra tekrar deneyin.",
            _ => $"İstek başarısız oldu ({(int)response.StatusCode})."
        };
    }

    private static string Query(params (string Key, string? Value)[] items)
    {
        var parts = items.Where(i => !string.IsNullOrWhiteSpace(i.Value))
            .Select(i => $"{i.Key}={Uri.EscapeDataString(i.Value!)}")
            .ToList();
        return parts.Count == 0 ? string.Empty : "?" + string.Join('&', parts);
    }
}
