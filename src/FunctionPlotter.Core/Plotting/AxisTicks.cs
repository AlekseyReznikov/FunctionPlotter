using System.Globalization;

namespace FunctionPlotter.Core.Plotting;

/// <summary>
/// Розрахунок «красивого» кроку поділок осей (1, 2, 5 × 10ⁿ) та форматування підписів.
/// </summary>
public static class AxisTicks
{
    /// <summary>Крок поділок, щоб на відрізку довжиною span було приблизно targetCount поділок.</summary>
    public static double NiceStep(double span, double targetCount)
    {
        if (!(span > 0) || !(targetCount > 0) || !double.IsFinite(span))
            return 1;

        double raw = span / targetCount;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double normalized = raw / magnitude;

        double nice = normalized switch
        {
            < 1.5 => 1,
            < 3.5 => 2,
            < 7.5 => 5,
            _ => 10
        };

        return nice * magnitude;
    }

    /// <summary>Значення поділок, кратні кроку, у межах [min; max].</summary>
    public static IEnumerable<double> Ticks(double min, double max, double step)
    {
        if (!(step > 0) || !(min < max))
            yield break;

        long first = (long)Math.Ceiling(min / step);
        long last = (long)Math.Floor(max / step);
        if (last - first > 2000)
            yield break;

        for (long k = first; k <= last; k++)
            yield return k * step;
    }

    /// <summary>Форматування підпису з кількістю знаків, що відповідає кроку.</summary>
    public static string Format(double value, double step, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;

        if (Math.Abs(value) < step * 1e-6)
            return "0";

        if (Math.Abs(value) >= 1e6 || step < 1e-5)
            return value.ToString("G4", culture);

        int decimals = Math.Max(0, (int)-Math.Floor(Math.Log10(step) + 1e-9));
        return value.ToString("F" + decimals, culture);
    }
}
