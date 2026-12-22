namespace EmlakCrm.Mobile;

/// <summary>Shell rotaları. Mutlak rotalar (<c>//</c>) gezinme yığınını sıfırlar.</summary>
public static class Routes
{
    public const string Login = "//login";
    public const string Today = "//main/today";
    public const string Customers = "//main/customers";
    public const string Properties = "//main/properties";

    /// <summary>Sekme dışı detay sayfaları; <see cref="AppShell"/> içinde kaydedilir.</summary>
    public const string CustomerDetail = "customer";
    public const string PropertyDetail = "property";

    public static string Customer(Guid id) => $"{CustomerDetail}?id={id}";
    public static string Property(Guid id) => $"{PropertyDetail}?id={id}";
}
