namespace FunctionPlotter.Core.Numerics;

/// <summary>Результат дослідження функції на відрізку.</summary>
public sealed class AnalysisResult
{
    public required double From { get; init; }
    public required double To { get; init; }
    public required IReadOnlyList<CharacteristicPoint> Roots { get; init; }
    public required IReadOnlyList<CharacteristicPoint> Minima { get; init; }
    public required IReadOnlyList<CharacteristicPoint> Maxima { get; init; }
    public CharacteristicPoint? YIntercept { get; init; }
    public Parity Parity { get; init; }

    /// <summary>Усі характерні точки, впорядковані за x.</summary>
    public IReadOnlyList<CharacteristicPoint> AllPoints =>
        Roots.Concat(Minima).Concat(Maxima)
            .Concat(YIntercept is null ? Enumerable.Empty<CharacteristicPoint>() : new[] { YIntercept })
            .OrderBy(p => p.X)
            .ThenBy(p => p.Kind)
            .ToList();

    public string ParityText => Parity switch
    {
        Parity.Even => "парна",
        Parity.Odd => "непарна",
        Parity.Neither => "ні парна, ні непарна",
        _ => "не визначено"
    };
}

/// <summary>
/// Дослідження функції на відрізку [a; b]: нулі, екстремуми, перетин з віссю Oy,
/// парність, точки перетину двох графіків.
/// </summary>
public static class FunctionAnalyzer
{
    /// <summary>Кількість кроків сітки для відокремлення коренів і екстремумів.</summary>
    public const int DefaultSteps = 4000;

    private const double ZeroTolerance = 1e-9;

    public static AnalysisResult Analyze(Func<double, double> f, double a, double b, int steps = DefaultSteps)
    {
        ValidateInterval(a, b, steps);

        var extrema = FindExtrema(f, a, b, steps);
        var minima = extrema.Where(p => p.Kind == PointKind.Minimum).ToList();
        var maxima = extrema.Where(p => p.Kind == PointKind.Maximum).ToList();

        var rootXs = FindRoots(f, a, b, steps).ToList();

        // Корені парної кратності (x² = 0 у точці 0) не змінюють знак — це екстремуми з y ≈ 0.
        foreach (var e in extrema)
        {
            if (Math.Abs(e.Y) < 1e-7 && !rootXs.Any(r => Close(r, e.X, b - a)))
                rootXs.Add(e.X);
        }

        var roots = rootXs
            .OrderBy(x => x)
            .Select(x => new CharacteristicPoint(PointKind.Root, Clean(x), 0))
            .ToList();

        CharacteristicPoint? yIntercept = null;
        if (a <= 0 && 0 <= b)
        {
            double y0 = f(0);
            if (double.IsFinite(y0))
                yIntercept = new CharacteristicPoint(PointKind.YIntercept, 0, Clean(y0));
        }

        return new AnalysisResult
        {
            From = a,
            To = b,
            Roots = roots,
            Minima = minima,
            Maxima = maxima,
            YIntercept = yIntercept,
            Parity = DetermineParity(f, Math.Max(Math.Abs(a), Math.Abs(b)))
        };
    }

    /// <summary>
    /// Пошук нулів функції: відокремлення коренів на сітці (зміна знаку між сусідніми вузлами)
    /// та уточнення методом бісекції. Точки розриву (наприклад, x = 0 для 1/x),
    /// де знак змінюється без проходження через нуль, відкидаються.
    /// </summary>
    public static IReadOnlyList<double> FindRoots(Func<double, double> f, double a, double b, int steps = DefaultSteps)
    {
        ValidateInterval(a, b, steps);

        var roots = new List<double>();
        double dx = (b - a) / steps;
        double x0 = a;
        double f0 = f(x0);

        for (int i = 1; i <= steps; i++)
        {
            double x1 = i == steps ? b : a + i * dx;
            double f1 = f(x1);

            if (double.IsFinite(f0) && double.IsFinite(f1))
            {
                if (f0 == 0)
                {
                    AddUnique(roots, x0, b - a);
                }
                else if (f1 != 0 && Math.Sign(f0) != Math.Sign(f1))
                {
                    double r = NumericMethods.Bisection(f, x0, x1, f0);
                    double fr = f(r);
                    double scale = 1 + Math.Max(Math.Abs(f0), Math.Abs(f1));
                    if (double.IsFinite(fr) && Math.Abs(fr) <= 1e-6 * scale)
                        AddUnique(roots, r, b - a);
                }

                if (i == steps && f1 == 0)
                    AddUnique(roots, x1, b - a);
            }

            x0 = x1;
            f0 = f1;
        }

        return roots;
    }

    /// <summary>
    /// Пошук локальних екстремумів: на сітці шукаються вузли, значення в яких більше (менше)
    /// за обидва сусідні, після чого положення уточнюється методом золотого перетину.
    /// Хибні «екстремуми» біля полюсів (tan x, 1/x²) відсіюються перевіркою на розрив.
    /// </summary>
    public static IReadOnlyList<CharacteristicPoint> FindExtrema(Func<double, double> f, double a, double b,
        int steps = DefaultSteps)
    {
        ValidateInterval(a, b, steps);

        var xs = new double[steps + 1];
        var ys = new double[steps + 1];
        double dx = (b - a) / steps;
        for (int i = 0; i <= steps; i++)
        {
            xs[i] = i == steps ? b : a + i * dx;
            ys[i] = f(xs[i]);
        }

        var result = new List<CharacteristicPoint>();

        for (int i = 1; i < steps; i++)
        {
            double yl = ys[i - 1], y = ys[i], yr = ys[i + 1];
            if (!double.IsFinite(yl) || !double.IsFinite(y) || !double.IsFinite(yr))
                continue;

            bool isMax = y > yl && y > yr;
            bool isMin = y < yl && y < yr;
            if (!isMax && !isMin)
                continue;

            if (NumericMethods.HasDiscontinuity(f, xs[i - 1], xs[i], yl, y) ||
                NumericMethods.HasDiscontinuity(f, xs[i], xs[i + 1], y, yr))
                continue;

            Func<double, double> target = isMax ? x => -f(x) : f;
            double xe = NumericMethods.GoldenSectionMinimum(target, xs[i - 1], xs[i + 1]);
            double ye = f(xe);

            // Уточнене значення не може бути гіршим за вузлове; інакше лишаємо вузол сітки.
            if (!double.IsFinite(ye) || (isMax ? ye < y : ye > y))
            {
                xe = xs[i];
                ye = y;
            }

            // Похибка золотого перетину ~1e-8: значення, близькі до 0, вважаємо нулем.
            if (Math.Abs(xe) < 1e-7 * (b - a))
                xe = 0;

            var kind = isMax ? PointKind.Maximum : PointKind.Minimum;
            if (!result.Any(p => p.Kind == kind && Close(p.X, xe, b - a)))
                result.Add(new CharacteristicPoint(kind, Clean(xe), Clean(ye)));
        }

        return result;
    }

    /// <summary>Точки перетину графіків y = f(x) та y = g(x) — нулі різниці f(x) − g(x).</summary>
    public static IReadOnlyList<CharacteristicPoint> FindIntersections(Func<double, double> f,
        Func<double, double> g, double a, double b, int steps = DefaultSteps)
    {
        double Difference(double x) => f(x) - g(x);

        var xs = FindRoots(Difference, a, b, steps).ToList();

        // Дотик графіків (без зміни знаку різниці) — екстремум різниці з нульовим значенням.
        foreach (var e in FindExtrema(Difference, a, b, steps))
        {
            if (Math.Abs(e.Y) < 1e-7 && !xs.Any(x => Close(x, e.X, b - a)))
                xs.Add(e.X);
        }

        return xs
            .OrderBy(x => x)
            .Select(x => new CharacteristicPoint(PointKind.Intersection, Clean(x), Clean(f(x))))
            .Where(p => double.IsFinite(p.Y))
            .ToList();
    }

    /// <summary>
    /// Числова перевірка парності: порівнюються f(x) і f(−x) у 200 точках проміжку (0; r].
    /// </summary>
    public static Parity DetermineParity(Func<double, double> f, double radius)
    {
        if (!(radius > 0) || !double.IsFinite(radius))
            return Parity.Unknown;

        int checkedPairs = 0;
        bool even = true, odd = true;

        for (int i = 1; i <= 200; i++)
        {
            double x = radius * i / 200.0;
            double p = f(x);
            double q = f(-x);

            bool pFinite = double.IsFinite(p), qFinite = double.IsFinite(q);
            if (pFinite != qFinite)
                return Parity.Neither; // область визначення несиметрична

            if (!pFinite)
                continue;

            checkedPairs++;
            double tolerance = 1e-9 * (1 + Math.Abs(p) + Math.Abs(q));
            if (Math.Abs(p - q) > tolerance) even = false;
            if (Math.Abs(p + q) > tolerance) odd = false;
            if (!even && !odd)
                return Parity.Neither;
        }

        if (checkedPairs < 5)
            return Parity.Unknown;

        return even ? Parity.Even : odd ? Parity.Odd : Parity.Neither;
    }

    private static void AddUnique(List<double> roots, double x, double span)
    {
        if (!roots.Any(r => Close(r, x, span)))
            roots.Add(x);
    }

    private static bool Close(double p, double q, double span) => Math.Abs(p - q) <= 1e-6 * span;

    /// <summary>Прибирає «шум» на кшталт 1.2E-17 замість 0.</summary>
    private static double Clean(double value) => Math.Abs(value) < ZeroTolerance ? 0 : value;

    private static void ValidateInterval(double a, double b, int steps)
    {
        if (!double.IsFinite(a) || !double.IsFinite(b) || !(a < b))
            throw new ArgumentException("Некоректний відрізок дослідження: потрібно a < b.");
        if (steps < 2)
            throw new ArgumentOutOfRangeException(nameof(steps));
    }
}
