using System.Text;

namespace EmlakCrm.Mobile.Services;

/// <summary>Türkiye telefon numaralarını arama ve WhatsApp için uluslararası biçime çevirir.</summary>
public static class PhoneNumber
{
    /// <summary>Yalnızca rakamlardan oluşan uluslararası numara ("905321112233"). Tanınmayan biçimde null döner.</summary>
    public static string? ToInternational(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        if (phone.TrimStart().StartsWith("+") && digits.Length >= 10) return digits;
        if (digits.StartsWith("00") && digits.Length >= 12) return digits[2..];
        if (digits.Length == 11 && digits[0] == '0') return "90" + digits[1..];
        if (digits.Length == 10 && digits[0] == '5') return "90" + digits;
        if (digits.Length == 12 && digits.StartsWith("90")) return digits;
        return null;
    }

    public static string? WhatsAppUrl(string? phone, string? text = null)
    {
        var number = ToInternational(phone);
        if (number is null) return null;
        var url = $"https://wa.me/{number}";
        return string.IsNullOrWhiteSpace(text) ? url : $"{url}?text={Uri.EscapeDataString(text)}";
    }
}
