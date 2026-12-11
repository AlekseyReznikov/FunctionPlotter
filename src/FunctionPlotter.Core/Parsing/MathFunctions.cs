namespace FunctionPlotter.Core.Parsing;

/// <summary>
/// Реєстр підтримуваних елементарних функцій і констант.
/// Назви нечутливі до регістру; для частини функцій є українські/шкільні синоніми (tg, ctg, lg...).
/// </summary>
public static class MathFunctions
{
    private static readonly Dictionary<string, Func<double, double>> Functions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["sin"] = Math.Sin,
            ["cos"] = Math.Cos,
            ["tan"] = Math.Tan,
            ["tg"] = Math.Tan,
            ["cot"] = Cot,
            ["ctg"] = Cot,
            ["asin"] = Math.Asin,
            ["arcsin"] = Math.Asin,
            ["acos"] = Math.Acos,
            ["arccos"] = Math.Acos,
            ["atan"] = Math.Atan,
            ["arctan"] = Math.Atan,
            ["arctg"] = Math.Atan,
            ["sinh"] = Math.Sinh,
            ["sh"] = Math.Sinh,
            ["cosh"] = Math.Cosh,
            ["ch"] = Math.Cosh,
            ["tanh"] = Math.Tanh,
            ["th"] = Math.Tanh,
            ["sqrt"] = Math.Sqrt,
            ["cbrt"] = Math.Cbrt,
            ["abs"] = Math.Abs,
            ["ln"] = Math.Log,
            ["lg"] = Math.Log10,
            ["log"] = Math.Log10,
            ["log10"] = Math.Log10,
            ["log2"] = Math.Log2,
            ["exp"] = Math.Exp,
            ["sign"] = Sign,
            ["sgn"] = Sign,
            ["floor"] = Math.Floor,
            ["ceil"] = Math.Ceiling,
            ["round"] = x => Math.Round(x, MidpointRounding.AwayFromZero)
        };

    private static readonly Dictionary<string, double> Constants =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["pi"] = Math.PI,
            ["π"] = Math.PI,
            ["e"] = Math.E
        };

    /// <summary>Перелік основних назв функцій (для довідки).</summary>
    public static IReadOnlyList<string> FunctionNames { get; } =
    [
        "sin", "cos", "tan (tg)", "cot (ctg)", "asin (arcsin)", "acos (arccos)", "atan (arctg)",
        "sinh", "cosh", "tanh", "sqrt", "cbrt", "abs", "ln", "lg (log)", "log2", "exp",
        "sign", "floor", "ceil", "round"
    ];

    public static bool TryGetFunction(string name, out Func<double, double> function)
    {
        if (Functions.TryGetValue(name, out var f))
        {
            function = f;
            return true;
        }

        function = static _ => double.NaN;
        return false;
    }

    public static bool TryGetConstant(string name, out double value) =>
        Constants.TryGetValue(name, out value);

    private static double Cot(double x) => 1.0 / Math.Tan(x);

    // Math.Sign кидає виняток для NaN, тому власна реалізація.
    private static double Sign(double x) => x > 0 ? 1 : x < 0 ? -1 : x == 0 ? 0 : double.NaN;
}
