using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using CorrecteurFRJocelyn.Models;

namespace CorrecteurFRJocelyn.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool flag = value is bool b && b;
        if (Invert)
        {
            flag = !flag;
        }
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool visible = value is Visibility v && v == Visibility.Visible;
        return Invert ? !visible : visible;
    }
}

public sealed class OllamaStateToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush ReadyBrush = new(Color.FromRgb(0x75, 0xB9, 0xA2));
    private static readonly SolidColorBrush CheckingBrush = new(Color.FromRgb(0xE5, 0xA9, 0x6D));
    private static readonly SolidColorBrush ErrorBrush = new(Color.FromRgb(0xD9, 0x7A, 0x7A));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is OllamaConnectionState state
            ? state switch
            {
                OllamaConnectionState.Pret => ReadyBrush,
                OllamaConnectionState.Verification => CheckingBrush,
                _ => ErrorBrush
            }
            : CheckingBrush;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class CorrectionModeToLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is CorrectionMode mode ? mode.ToDisplayName() : value?.ToString() ?? string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class ThemeToLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is AppTheme theme
            ? theme == AppTheme.Sombre ? "Sombre" : "Clair"
            : value?.ToString() ?? string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class AiEngineToLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is AiEngineType engine ? engine.ToDisplayName() : value?.ToString() ?? string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class OmniRouteStateToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush ReadyBrush = new(Color.FromRgb(0x70, 0xC9, 0xA6));
    private static readonly SolidColorBrush CheckingBrush = new(Color.FromRgb(0xE5, 0xA9, 0x6D));
    private static readonly SolidColorBrush ErrorBrush = new(Color.FromRgb(0xD9, 0x7A, 0x7A));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is OmniRouteConnectionState state
            ? state switch
            {
                OmniRouteConnectionState.Pret => ReadyBrush,
                OmniRouteConnectionState.Verification => CheckingBrush,
                _ => ErrorBrush
            }
            : CheckingBrush;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
