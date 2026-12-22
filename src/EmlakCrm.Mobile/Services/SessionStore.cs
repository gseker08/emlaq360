using System.Text.Json;

namespace EmlakCrm.Mobile.Services;

public record Session(
    string Token, DateTime ExpiresAt, Guid UserId, string FullName,
    Guid OfficeId = default, string OfficeName = "", EmlakCrm.Domain.UserRole Role = EmlakCrm.Domain.UserRole.Agent)
{
    public bool IsManager => Role == EmlakCrm.Domain.UserRole.Manager;

    /// <summary>Süresi dolmak üzere olan token'ı geçersiz sayar; istek yolda bitmesin.</summary>
    public bool IsValid => ExpiresAt > DateTime.UtcNow.AddMinutes(1);
}

/// <summary>Oturumu (JWT ve kullanıcı bilgisi) cihazın güvenli deposunda tutar.</summary>
public interface ISessionStore
{
    Session? Current { get; }
    Task<Session?> LoadAsync();
    Task SaveAsync(Session session);
    void Clear();
}

public class SessionStore(ISecureStorage secureStorage) : ISessionStore
{
    private const string Key = "session";

    public Session? Current { get; private set; }

    public async Task<Session?> LoadAsync()
    {
        if (Current is not null) return Current;
        try
        {
            var json = await secureStorage.GetAsync(Key);
            Current = json is null ? null : JsonSerializer.Deserialize<Session>(json);
        }
        catch (Exception)
        {
            // Güvenli depo okunamazsa (ör. yeniden kurulumdan sonra anahtar değişmişse) oturumu sıfırla.
            Clear();
        }
        return Current;
    }

    public async Task SaveAsync(Session session)
    {
        Current = session;
        await secureStorage.SetAsync(Key, JsonSerializer.Serialize(session));
    }

    public void Clear()
    {
        Current = null;
        secureStorage.Remove(Key);
    }
}
