using System.Globalization;
using FitSyntax.Models;
using FitSyntax.Services;

namespace FitSyntax.Converters;

public class ExerciseStatusConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not ExerciseStatus status)
            return parameter as string == "Color" ? Colors.Transparent : string.Empty;

        if (string.Equals(parameter as string, "Color", StringComparison.OrdinalIgnoreCase))
        {
            return status switch
            {
                ExerciseStatus.Completed => ThemeResources.GetColor("Success", Colors.LightGreen),
                ExerciseStatus.InProgress => ThemeResources.GetColor("Primary", Colors.LightBlue),
                _ => ThemeResources.GetColor("TextSecondary", Colors.LightGray)
            };
        }

        return status switch
        {
            ExerciseStatus.Completed => "✓ Completed",
            ExerciseStatus.InProgress => "● In Progress",
            _ => "Upcoming"
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
