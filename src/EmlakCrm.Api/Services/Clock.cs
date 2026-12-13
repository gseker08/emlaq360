namespace EmlakCrm.Api.Services;

/// <summary>"Bugün" ve "bu hafta" Türkiye saatine göre hesaplanır.</summary>
public static class Clock
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    public static DateOnly TodayInIstanbul() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Istanbul));

    /// <summary>Verilen İstanbul gününün başlangıcı, UTC olarak.</summary>
    public static DateTime StartOfDayUtc(DateOnly day) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), Istanbul);

    /// <summary>İçinde bulunulan haftanın pazartesisi.</summary>
    public static DateOnly StartOfWeek(DateOnly day) =>
        day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
}
