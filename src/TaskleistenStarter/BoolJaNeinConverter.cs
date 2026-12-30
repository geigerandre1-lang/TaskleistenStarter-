using System.Globalization;
using System.Windows.Data;

namespace TaskleistenStarter;

public sealed class BoolJaNeinConverter : IValueConverter
{
    public static BoolJaNeinConverter Instance { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? "Ja" : "Nein";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
