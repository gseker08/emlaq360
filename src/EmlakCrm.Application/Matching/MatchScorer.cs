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

    /// <summary>
    /// Puanın gerekçelerini danışmanın müşteriye söyleyebileceği kısa cümlelerle verir.
    /// <see cref="Score"/> ile aynı kuralları izler; puanı 0 olan çift için boş döner.
    /// </summary>
    public static List<MatchReason> Explain(CustomerNeed need, Property property)
    {
        var reasons = new List<MatchReason>();
        if (Score(need, property) == 0) return reasons;

        if (!string.IsNullOrWhiteSpace(need.District))
            reasons.Add(SameText(need.District, property.District)
                ? new(true, "İlçe uyuyor")
                : new(false, $"İlçe farklı ({property.District})"));

        if (need.MinPrice is not null || need.MaxPrice is not null)
        {
            if (need.MinPrice is not null && property.Price < need.MinPrice)
                reasons.Add(new(false, "Bütçenin altında"));
            else if (need.MaxPrice is null || property.Price <= need.MaxPrice)
                reasons.Add(new(true, "Bütçe uygun"));
            else
            {
                var over = (int)Math.Ceiling((property.Price / need.MaxPrice.Value - 1) * 100);
                reasons.Add(new(false, $"Bütçenin %{over} üstünde"));
            }
        }

        if (need.MinRooms is not null)
            reasons.Add(property.Rooms >= need.MinRooms
                ? new(true, "Oda sayısı uygun")
                : new(false, $"{need.MinRooms - property.Rooms} oda eksik"));

        if (need.MinArea is not null || need.MaxArea is not null)
        {
            if (need.MinArea is not null && property.Area < need.MinArea)
                reasons.Add(new(false, $"Alan küçük ({property.Area} m²)"));
            else if (need.MaxArea is not null && property.Area > need.MaxArea)
                reasons.Add(new(false, $"Alan büyük ({property.Area} m²)"));
            else reasons.Add(new(true, "Alan uygun"));
        }
        return reasons;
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

/// <summary>Eşleşme puanının bir gerekçesi. <see cref="IsPositive"/> false ise talepten sapmadır.</summary>
public record MatchReason(bool IsPositive, string Text);
