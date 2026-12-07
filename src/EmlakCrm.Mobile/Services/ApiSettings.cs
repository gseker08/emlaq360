namespace EmlakCrm.Mobile.Services;

/// <summary>API sunucu adresini tutar. Adres giriş ekranından değiştirilebilir ve cihazda saklanır.</summary>
public interface IApiSettings
{
    Uri BaseAddress { get; set; }
}

public class ApiSettings(IPreferences preferences) : IApiSettings
{
    private const string Key = "api_base_address";

    /// <summary>
    /// Geliştirme varsayılanı: API'nin <c>http</c> profili (port 5167).
    /// Android emülatöründe bilgisayarın localhost'u 10.0.2.2 adresindedir.
    /// Gerçek cihazda bilgisayarın yerel ağ IP'si girilmelidir.
    /// </summary>
    public static Uri DefaultBaseAddress =>
        new(OperatingSystem.IsAndroid() ? "http://10.0.2.2:5167/" : "http://localhost:5167/");

    public Uri BaseAddress
    {
        get => Uri.TryCreate(preferences.Get(Key, string.Empty), UriKind.Absolute, out var uri) ? uri : DefaultBaseAddress;
        set => preferences.Set(Key, Normalize(value).ToString());
    }

    /// <summary>Göreli yolların doğru birleşmesi için adresin sonunda '/' olmasını sağlar.</summary>
    public static Uri Normalize(Uri uri) =>
        uri.AbsoluteUri.EndsWith('/') ? uri : new Uri(uri.AbsoluteUri + "/");
}
