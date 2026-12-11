using FunctionPlotter.Core.Numerics;

namespace FunctionPlotter.Core.Plotting;

/// <summary>Точка у світових координатах.</summary>
public readonly record struct PlotPoint(double X, double Y);

/// <summary>
/// Табулювання функції для побудови графіка. Результат — набір неперервних ділянок
/// (сегментів): у точках розриву та поза областю визначення лінія переривається,
/// щоб, наприклад, гілки гіперболи не з'єднувалися вертикальною лінією.
/// </summary>
public static class FunctionSampler
{
    /// <param name="f">Функція.</param>
    /// <param name="xMin">Початок відрізка.</param>
    /// <param name="xMax">Кінець відрізка.</param>
    /// <param name="samples">Кількість вузлів (зазвичай 1–2 на піксель).</param>
    /// <param name="ySpan">Висота видимої області — для оцінки «великого стрибка».</param>
    public static IReadOnlyList<IReadOnlyList<PlotPoint>> Sample(Func<double, double> f, double xMin, double xMax,
        int samples, double ySpan)
    {
        if (samples < 2)
            throw new ArgumentOutOfRangeException(nameof(samples));
        if (!(xMin < xMax))
            throw new ArgumentException("xMin має бути меншим за xMax.");

        var segments = new List<IReadOnlyList<PlotPoint>>();
        var current = new List<PlotPoint>();
        double dx = (xMax - xMin) / (samples - 1);
        double jumpThreshold = 0.05 * Math.Abs(ySpan);

        double prevX = double.NaN, prevY = double.NaN;
        bool prevValid = false;

        for (int i = 0; i < samples; i++)
        {
            double x = i == samples - 1 ? xMax : xMin + i * dx;
            double y = f(x);
            bool valid = double.IsFinite(y);

            if (!valid)
            {
                if (prevValid)
                {
                    // Межа області визначення праворуч: уточнюємо останню визначену точку.
                    var edge = FindDomainEdge(f, prevX, x);
                    if (edge is { } e)
                        current.Add(e);
                    Flush(segments, ref current);
                }

                prevValid = false;
                prevX = x;
                prevY = y;
                continue;
            }

            if (!prevValid && i > 0)
            {
                // Межа області визначення ліворуч (наприклад, sqrt(x) у точці 0).
                var edge = FindDomainEdge(f, x, prevX);
                if (edge is { } e)
                    current.Add(e);
            }
            else if (prevValid && Math.Abs(y - prevY) > jumpThreshold &&
                     NumericMethods.HasDiscontinuity(f, prevX, x, prevY, y))
            {
                Flush(segments, ref current);
            }

            current.Add(new PlotPoint(x, y));
            prevValid = true;
            prevX = x;
            prevY = y;
        }

        Flush(segments, ref current);
        return segments;
    }

    private static void Flush(List<IReadOnlyList<PlotPoint>> segments, ref List<PlotPoint> current)
    {
        if (current.Count > 0)
            segments.Add(current);
        current = new List<PlotPoint>();
    }

    /// <summary>
    /// Бісекцією знаходить останню точку, де функція ще визначена, між
    /// xValid (визначена) та xInvalid (не визначена).
    /// </summary>
    private static PlotPoint? FindDomainEdge(Func<double, double> f, double xValid, double xInvalid)
    {
        double good = xValid, bad = xInvalid;
        double goodY = f(good);
        if (!double.IsFinite(goodY))
            return null;

        for (int i = 0; i < 40; i++)
        {
            double m = 0.5 * (good + bad);
            if (m == good || m == bad)
                break;
            double y = f(m);
            if (double.IsFinite(y))
            {
                good = m;
                goodY = y;
            }
            else
            {
                bad = m;
            }
        }

        return good == xValid ? null : new PlotPoint(good, goodY);
    }
}
