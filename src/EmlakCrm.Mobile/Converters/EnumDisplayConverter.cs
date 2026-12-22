using System.Globalization;
using EmlakCrm.Domain;

namespace EmlakCrm.Mobile.Converters;

/// <summary>Domain enum'larını Türkçe etiketlere çevirir.</summary>
public class EnumDisplayConverter : IValueConverter
{
    private static readonly Dictionary<Enum, string> Labels = new()
    {
        [ListingType.Sale] = "Satılık",
        [ListingType.Rent] = "Kiralık",
        [PropertyType.Apartment] = "Daire",
        [PropertyType.House] = "Müstakil",
        [PropertyType.Land] = "Arsa",
        [PropertyType.Commercial] = "İşyeri",
        [CustomerType.Buyer] = "Alıcı",
        [CustomerType.Tenant] = "Kiracı",
        [CustomerType.Seller] = "Satıcı",
        [CustomerType.Landlord] = "Ev sahibi",
        [CustomerStatus.Active] = "Aktif",
        [CustomerStatus.Passive] = "Pasif",
        [CustomerStatus.Closed] = "Kapandı",
        [PropertyStatus.Active] = "Aktif",
        [PropertyStatus.Reserved] = "Opsiyonlu",
        [PropertyStatus.Sold] = "Satıldı",
        [PropertyStatus.Rented] = "Kiralandı",
        [PropertyStatus.Passive] = "Pasif",
        [ViewingOutcome.Pending] = "Bekliyor",
        [ViewingOutcome.Liked] = "Beğendi",
        [ViewingOutcome.Maybe] = "Kararsız",
        [ViewingOutcome.Disliked] = "Beğenmedi",
        [ViewingOutcome.Cancelled] = "İptal",
    };

    public static string ToDisplay(Enum value) => Labels.TryGetValue(value, out var label) ? label : value.ToString();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Enum e ? ToDisplay(e) : value;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
