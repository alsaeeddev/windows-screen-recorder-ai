using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace ScreenRecorder.Converters;

public class BoolToRecordColorConverter : IValueConverter
{
    public static readonly BoolToRecordColorConverter Instance = new();
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        (bool)value
            ? new SolidColorBrush(Color.FromRgb(239, 68, 68))   // red when recording
            : new SolidColorBrush(Color.FromRgb(124, 58, 237));  // purple when idle

    public object ConvertBack(object value, Type t, object p, CultureInfo c) => DependencyProperty.UnsetValue;
}

public class BoolToVisibilityConverter : IValueConverter
{
    public static readonly BoolToVisibilityConverter Instance = new();
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        (bool)value ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => DependencyProperty.UnsetValue;
}

public class InverseBoolToVisibilityConverter : IValueConverter
{
    public static readonly InverseBoolToVisibilityConverter Instance = new();
    public object Convert(object value, Type t, object p, CultureInfo c) =>
        (bool)value ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => DependencyProperty.UnsetValue;
}

public class BoolToStringConverter : IValueConverter
{
    public string? TrueValue  { get; set; }
    public string? FalseValue { get; set; }
    public object? Convert(object value, Type t, object p, CultureInfo c) =>
        (bool)value ? TrueValue : FalseValue;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => DependencyProperty.UnsetValue;
}
