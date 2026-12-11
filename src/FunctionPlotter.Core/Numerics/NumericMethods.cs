namespace FunctionPlotter.Core.Numerics;

/// <summary>
/// Базові чисельні методи: похідна, метод бісекції, метод золотого перетину,
/// виявлення розривів функції.
/// </summary>
public static class NumericMethods
{
    /// <summary>Золотий переріз φ - 1 ≈ 0.618.</summary>
    private static readonly double InvPhi = (Math.Sqrt(5) - 1) / 2;

    public static bool IsFinite(double value) => double.IsFinite(value);

    /// <summary>Центральна різницева похідна f'(x) ≈ (f(x+h) − f(x−h)) / 2h.</summary>
    public static double Derivative(Func<double, double> f, double x)
    {
        double h = 1e-5 * Math.Max(1.0, Math.Abs(x));
        return (f(x + h) - f(x - h)) / (2 * h);
    }

    /// <summary>
    /// Метод бісекції (половинного ділення). Передумова: f(a) і f(b) мають різні знаки.
    /// Похибка після n кроків: (b − a) / 2ⁿ.
    /// </summary>
    public static double Bisection(Func<double, double> f, double a, double b, double fa, int maxIterations = 200)
    {
        for (int i = 0; i < maxIterations; i++)
        {
            double m = 0.5 * (a + b);
            if (m <= a || m >= b)
                break; // досягнуто межі точності double

            double fm = f(m);
            if (fm == 0)
                return m;

            if (!IsFinite(fm))
            {
                // Невизначене значення всередині — звужуємо в бік точки з визначеним значенням.
                return m;
            }

            if (Math.Sign(fm) == Math.Sign(fa))
            {
                a = m;
                fa = fm;
            }
            else
            {
                b = m;
            }
        }

        return 0.5 * (a + b);
    }

    /// <summary>
    /// Метод золотого перетину — пошук мінімуму унімодальної функції на [a; b]
    /// без обчислення похідної. Для пошуку максимуму передається −f.
    /// </summary>
    public static double GoldenSectionMinimum(Func<double, double> f, double a, double b, int maxIterations = 200)
    {
        double c = b - InvPhi * (b - a);
        double d = a + InvPhi * (b - a);
        double fc = f(c);
        double fd = f(d);

        for (int i = 0; i < maxIterations; i++)
        {
            if (Math.Abs(b - a) <= 1e-12 * (1 + Math.Abs(a) + Math.Abs(b)))
                break;

            // NaN трактуємо як «гірше» значення.
            bool leftBetter = Less(fc, fd);
            if (leftBetter)
            {
                b = d;
                d = c;
                fd = fc;
                c = b - InvPhi * (b - a);
                fc = f(c);
            }
            else
            {
                a = c;
                c = d;
                fc = fd;
                d = a + InvPhi * (b - a);
                fd = f(d);
            }
        }

        return 0.5 * (a + b);
    }

    private static bool Less(double p, double q)
    {
        if (double.IsNaN(p)) return false;
        if (double.IsNaN(q)) return true;
        return p < q;
    }

    /// <summary>
    /// Перевіряє, чи має функція розрив (полюс або стрибок) між x1 та x2.
    /// Інтервал послідовно ділиться навпіл у бік більшого перепаду значень.
    /// Для неперервної функції перепад зменшується до нуля, а для розриву — ні
    /// (для стрибка лишається сталим, для полюса — зростає).
    /// </summary>
    public static bool HasDiscontinuity(Func<double, double> f, double x1, double x2, double y1, double y2)
    {
        if (!IsFinite(y1) || !IsFinite(y2))
            return true;

        double initialJump = Math.Abs(y2 - y1);
        if (initialJump == 0)
            return false;

        double a = x1, b = x2, fa = y1, fb = y2;
        for (int i = 0; i < 50; i++)
        {
            double m = 0.5 * (a + b);
            if (m <= a || m >= b)
                break;

            double fm = f(m);
            if (!IsFinite(fm))
                return true;

            if (Math.Abs(fm - fa) >= Math.Abs(fb - fm))
            {
                b = m;
                fb = fm;
            }
            else
            {
                a = m;
                fa = fm;
            }
        }

        return Math.Abs(fb - fa) > 1e-3 * initialJump;
    }
}
