using System.Globalization;

namespace EmlakCrm.Mobile.Converters;

/// <summary>API tarihleri UTC döner; ekranda cihaz saatiyle gösterilir.</summary>
public class UtcToLocalConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        DateTime d => DateTime.SpecifyKind(d, d.Kind == DateTimeKind.Unspecified ? DateTimeKind.Utc : d.Kind).ToLocalTime(),
        DateTimeOffset o => o.ToLocalTime().DateTime,
        _ => value
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
