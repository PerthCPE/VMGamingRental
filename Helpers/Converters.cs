using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace VMGamingRental.Helpers
{
    // Bool to Visibility converter
    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool boolValue = value is bool b && b;
            if (parameter?.ToString() == "Invert") boolValue = !boolValue;
            return boolValue ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => value is Visibility v && v == Visibility.Visible;
    }

    // Status to color converter for VM status indicators
    public class StatusToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value?.ToString()?.ToLower() switch
            {
                "active" or "running" or "inuse" => new SolidColorBrush(Color.FromRgb(16, 185, 129)),   // green
                "available" => new SolidColorBrush(Color.FromRgb(0, 212, 255)), // cyan
                "pending" or "provisioning" or "maintenance" => new SolidColorBrush(Color.FromRgb(245, 158, 11)), // amber
                "stopped" or "expired" or "offline" => new SolidColorBrush(Color.FromRgb(239, 68, 68)),   // red
                "open" => new SolidColorBrush(Color.FromRgb(59, 130, 246)),                    // blue
                "resolved" or "completed" => new SolidColorBrush(Color.FromRgb(16, 185, 129)),// green
                "admin" => new SolidColorBrush(Color.FromRgb(168, 85, 247)),                   // purple
                "user" => new SolidColorBrush(Color.FromRgb(59, 130, 246)),                    // blue
                _ => new SolidColorBrush(Color.FromRgb(139, 148, 158)),                       // gray
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    // Decimal to currency string
    public class CurrencyConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is decimal d) return d.ToString("C2", CultureInfo.GetCultureInfo("en-US"));
            return "$0.00";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    // DateTime formatter
    public class DateTimeFormatConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is DateTime dt)
            {
                string format = parameter?.ToString() ?? "MMM dd, yyyy HH:mm";
                return dt.ToString(format);
            }
            return string.Empty;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    // String to Visibility — visible if string is non-empty
    public class StringToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => string.IsNullOrEmpty(value?.ToString()) ? Visibility.Collapsed : Visibility.Visible;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    // Tab Visibility — show panel when SelectedTab matches parameter
    public class TabVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int selectedTab && int.TryParse(parameter?.ToString(), out int targetTab))
                return selectedTab == targetTab ? Visibility.Visible : Visibility.Collapsed;
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    // Active Nav Converter — returns "Active" tag when nav matches
    public class ActiveNavConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string activeNav = value?.ToString() ?? "";
            string targetNav = parameter?.ToString() ?? "";
            return activeNav == targetNav ? "Active" : "";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    // Passes multiple bound values as an object[] to a command parameter
    public class MultiValueToArrayConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
            => values.Clone();

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
