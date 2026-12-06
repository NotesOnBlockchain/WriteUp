using Avalonia.Data;
using Avalonia.Data.Converters;
using System;
using System.Globalization;

namespace WriteUpProject.Converters;

public static class StepConverters
{
    public static readonly IValueConverter IsCurrent = new StepComparisonConverter((currentStep, step) => currentStep == step);

    public static readonly IValueConverter IsComplete = new StepComparisonConverter((currentStep, step) => currentStep > step);

    private sealed class StepComparisonConverter(Func<int, int, bool> compare) : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is int currentStep && int.TryParse(parameter as string, NumberStyles.Integer, CultureInfo.InvariantCulture, out int step)
                ? compare(currentStep, step)
                : false;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            BindingOperations.DoNothing;
    }
}
