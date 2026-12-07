using EmlakCrm.Domain;

namespace EmlakCrm.Application.Matching;

/// <summary>
/// Bir portföyün bir müşteri talebine uygunluğunu 0-100 arasında puanlar.
/// İlan türü, mülk türü ve (belirtilmişse) şehir zorunludur; uymazsa puan 0'dır.
/// Talepte boş bırakılan ölçüt karşılanmış sayılır.
/// </summary>
public static class MatchScorer
{
    public const int MatchThreshold = 60;
    public const int NotifyThreshold = 80;

    private const decimal OverBudgetTolerance = 1.10m;

    public static int Score(CustomerNeed need, Property property)
    {
        if (need.ListingType != property.ListingType) return 0;
        if (need.PropertyType != property.PropertyType) return 0;
        if (!string.IsNullOrWhiteSpace(need.City) && !SameText(need.City, property.City)) return 0;

        var score = 0;

        if (string.IsNullOrWhiteSpace(need.District) || SameText(need.District, property.District))
            score += 35;

        score += PriceScore(need, property.Price);

        if (need.MinRooms is null || property.Rooms >= need.MinRooms)
            score += 15;

        var areaOk = (need.MinArea is null || property.Area >= need.MinArea)
                  && (need.MaxArea is null || property.Area <= need.MaxArea);
        if (areaOk) score += 15;

        return score;
    }

    private static int PriceScore(CustomerNeed need, decimal price)
    {
        if (need.MinPrice is not null && price < need.MinPrice) return 0;
        if (need.MaxPrice is null || price <= need.MaxPrice) return 35;
        return price <= need.MaxPrice * OverBudgetTolerance ? 15 : 0;
    }

    // Türkçe kültürüyle karşılaştırır: "KADIKÖY" ile "Kadıköy", "İzmir" ile "izmir" eşit sayılır.
    private static readonly System.Globalization.CultureInfo Tr = new("tr-TR");

    private static bool SameText(string a, string b) =>
        string.Compare(a.Trim(), b.Trim(), Tr, System.Globalization.CompareOptions.IgnoreCase) == 0;
}
