using System.Globalization;

namespace FunctionPlotter.App.Helpers;

/// <summary>Форматування та розбір чисел з урахуванням коми і крапки.</summary>
public static class NumberFormat
{
    public static string Format(double value)
    {
        if (double.IsNaN(value)) return "—";
        if (double.IsPositiveInfinity(value)) return "+∞";
        if (double.IsNegativeInfinity(value)) return "−∞";
        if (Math.Abs(value) < 1e-10) return "0";
        if (Math.Abs(value) >= 1e6 || Math.Abs(value) < 1e-4)
            return value.ToString("0.####E+0", CultureInfo.CurrentCulture);
        return value.ToString("0.####", CultureInfo.CurrentCulture);
    }

    /// <summary>Розбір числа, введеного користувачем: приймає і «2,5», і «2.5», а також «-pi».</summary>
    public static bool TryParse(string? text, out double value)
    {
        value = double.NaN;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string normalized = text.Trim().Replace(',', '.').Replace('−', '-');
        if (double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            return double.IsFinite(value);

        // Дозволяємо вирази без x: «2*pi», «-pi/2».
        if (Core.Parsing.ExpressionParser.TryParse(text, out var expression, out _) &&
            expression is { DependsOnX: false })
        {
            value = expression.Evaluate(0);
            return double.IsFinite(value);
        }

        return false;
    }
}
