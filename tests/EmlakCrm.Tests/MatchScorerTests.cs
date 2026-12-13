using EmlakCrm.Application.Matching;
using EmlakCrm.Domain;

namespace EmlakCrm.Tests;

public class MatchScorerTests
{
    private static CustomerNeed Need() => new()
    {
        ListingType = ListingType.Sale, PropertyType = PropertyType.Apartment,
        City = "İstanbul", District = "Kadıköy",
        MaxPrice = 5_000_000, MinRooms = 3, MinArea = 100, MaxArea = 160
    };

    private static Property Prop() => new()
    {
        ListingType = ListingType.Sale, PropertyType = PropertyType.Apartment,
        City = "İstanbul", District = "Kadıköy", Price = 4_800_000, Rooms = 3, Area = 120
    };

    [Fact]
    public void Full_match_scores_100() => Assert.Equal(100, MatchScorer.Score(Need(), Prop()));

    [Fact]
    public void Listing_type_mismatch_scores_0()
    {
        var p = Prop(); p.ListingType = ListingType.Rent;
        Assert.Equal(0, MatchScorer.Score(Need(), p));
    }

    [Fact]
    public void Property_type_mismatch_scores_0()
    {
        var p = Prop(); p.PropertyType = PropertyType.Land;
        Assert.Equal(0, MatchScorer.Score(Need(), p));
    }

    [Fact]
    public void City_mismatch_scores_0()
    {
        var p = Prop(); p.City = "Ankara";
        Assert.Equal(0, MatchScorer.Score(Need(), p));
    }

    [Fact]
    public void Different_district_loses_35()
    {
        var p = Prop(); p.District = "Üsküdar";
        Assert.Equal(65, MatchScorer.Score(Need(), p));
    }

    [Theory]
    [InlineData(5_000_000, 100)]  // tam bütçe sınırında
    [InlineData(5_500_000, 80)]   // %10 üstü: kısmi puan
    [InlineData(5_500_001, 65)]   // %10'dan fazla: fiyat puanı yok
    public void Price_over_budget(decimal price, int expected)
    {
        var p = Prop(); p.Price = price;
        Assert.Equal(expected, MatchScorer.Score(Need(), p));
    }

    [Fact]
    public void Price_below_minimum_gets_no_price_points()
    {
        var n = Need(); n.MinPrice = 4_900_000;
        Assert.Equal(65, MatchScorer.Score(n, Prop()));
    }

    [Fact]
    public void Too_few_rooms_loses_15()
    {
        var p = Prop(); p.Rooms = 2;
        Assert.Equal(85, MatchScorer.Score(Need(), p));
    }

    [Theory]
    [InlineData(99)]
    [InlineData(161)]
    public void Area_out_of_range_loses_15(int area)
    {
        var p = Prop(); p.Area = area;
        Assert.Equal(85, MatchScorer.Score(Need(), p));
    }

    [Fact]
    public void Empty_criteria_count_as_satisfied()
    {
        var n = new CustomerNeed { ListingType = ListingType.Sale, PropertyType = PropertyType.Apartment };
        Assert.Equal(100, MatchScorer.Score(n, Prop()));
    }

    [Theory]
    [InlineData("KADIKÖY", "İSTANBUL")]
    [InlineData(" kadıköy ", "istanbul")]
    public void Turkish_casing_and_whitespace_are_ignored(string district, string city)
    {
        var p = Prop(); p.District = district; p.City = city;
        Assert.Equal(100, MatchScorer.Score(Need(), p));
    }
}

public class MatchExplainTests
{
    private static CustomerNeed Need() => new()
    {
        ListingType = ListingType.Sale, PropertyType = PropertyType.Apartment, City = "İstanbul",
        District = "Kadıköy", MaxPrice = 5_000_000, MinRooms = 3, MinArea = 100
    };

    private static Property Flat(decimal price = 4_800_000, string district = "Kadıköy", int rooms = 3) => new()
    {
        ListingType = ListingType.Sale, PropertyType = PropertyType.Apartment, City = "İstanbul",
        District = district, Price = price, Rooms = rooms, Area = 120
    };

    [Fact]
    public void Perfect_match_has_only_positive_reasons()
    {
        var reasons = EmlakCrm.Application.Matching.MatchScorer.Explain(Need(), Flat());
        Assert.Equal(4, reasons.Count);
        Assert.All(reasons, r => Assert.True(r.IsPositive));
    }

    [Fact]
    public void Deviations_are_named()
    {
        var reasons = EmlakCrm.Application.Matching.MatchScorer.Explain(Need(), Flat(price: 5_450_000, district: "Üsküdar", rooms: 2));
        Assert.Contains(reasons, r => !r.IsPositive && r.Text == "İlçe farklı (Üsküdar)");
        Assert.Contains(reasons, r => !r.IsPositive && r.Text == "Bütçenin %9 üstünde");
        Assert.Contains(reasons, r => !r.IsPositive && r.Text == "1 oda eksik");
    }

    [Fact]
    public void Non_matching_pair_has_no_reasons()
    {
        var other = Flat();
        other.ListingType = ListingType.Rent;
        Assert.Empty(EmlakCrm.Application.Matching.MatchScorer.Explain(Need(), other));
    }
}
