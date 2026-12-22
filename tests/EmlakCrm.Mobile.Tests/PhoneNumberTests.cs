using EmlakCrm.Mobile.Services;

namespace EmlakCrm.Mobile.Tests;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("0532 111 22 33", "905321112233")]
    [InlineData("05321112233", "905321112233")]
    [InlineData("5321112233", "905321112233")]
    [InlineData("+90 532 111 22 33", "905321112233")]
    [InlineData("905321112233", "905321112233")]
    [InlineData("00905321112233", "905321112233")]
    [InlineData("+44 7700 900123", "447700900123")]
    public void Normalizes_to_international(string input, string expected) =>
        Assert.Equal(expected, PhoneNumber.ToInternational(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345")]
    [InlineData("abc")]
    public void Rejects_unrecognized(string? input) => Assert.Null(PhoneNumber.ToInternational(input));

    [Fact]
    public void WhatsApp_url_escapes_text()
    {
        Assert.Equal("https://wa.me/905321112233", PhoneNumber.WhatsAppUrl("0532 111 22 33"));
        Assert.Equal("https://wa.me/905321112233?text=Merhaba%20Ay%C5%9Fe%2C%20122%20m%C2%B2",
            PhoneNumber.WhatsAppUrl("0532 111 22 33", "Merhaba Ayşe, 122 m²"));
        Assert.Null(PhoneNumber.WhatsAppUrl("123"));
    }
}
