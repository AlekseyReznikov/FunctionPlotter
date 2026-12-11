namespace FunctionPlotter.Core.Plotting;

/// <summary>
/// Видима область координатної площини та перетворення «світові координати ↔ пікселі».
/// Підтримує масштабування відносно точки (під курсором) і панорамування.
/// </summary>
public sealed class Viewport
{
    public const double MinSpan = 1e-6;
    public const double MaxSpan = 1e8;
    public const double MaxCoordinate = 1e9;

    public Viewport(double xMin, double xMax, double yMin, double yMax)
    {
        SetRange(xMin, xMax, yMin, yMax);
    }

    public double XMin { get; private set; }
    public double XMax { get; private set; }
    public double YMin { get; private set; }
    public double YMax { get; private set; }

    /// <summary>Ширина області виведення в пікселях.</summary>
    public double PixelWidth { get; private set; } = 1;

    /// <summary>Висота області виведення в пікселях.</summary>
    public double PixelHeight { get; private set; } = 1;

    public double XSpan => XMax - XMin;
    public double YSpan => YMax - YMin;

    /// <summary>Подія зміни видимої області.</summary>
    public event EventHandler? Changed;

    /// <summary>Перевіряє коректність меж. Повертає текст помилки або null.</summary>
    public static string? Validate(double xMin, double xMax, double yMin, double yMax)
    {
        double[] all = [xMin, xMax, yMin, yMax];
        if (all.Any(v => !double.IsFinite(v)))
            return "Межі мають бути скінченними числами.";
        if (all.Any(v => Math.Abs(v) > MaxCoordinate))
            return $"Значення меж не можуть перевищувати {MaxCoordinate:0e0} за модулем.";
        if (!(xMin < xMax))
            return "Має виконуватися умова Xmin < Xmax.";
        if (!(yMin < yMax))
            return "Має виконуватися умова Ymin < Ymax.";
        if (xMax - xMin < MinSpan || yMax - yMin < MinSpan)
            return $"Діапазон занадто малий (мінімум {MinSpan:0e0}).";
        if (xMax - xMin > MaxSpan || yMax - yMin > MaxSpan)
            return $"Діапазон занадто великий (максимум {MaxSpan:0e0}).";
        return null;
    }

    public void SetRange(double xMin, double xMax, double yMin, double yMax)
    {
        string? error = Validate(xMin, xMax, yMin, yMax);
        if (error is not null)
            throw new ArgumentException(error);

        XMin = xMin;
        XMax = xMax;
        YMin = yMin;
        YMax = yMax;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Зміна розміру області виведення. Масштаб (одиниць на піксель) зберігається:
    /// лівий верхній кут лишається на місці, а область розширюється/звужується.
    /// </summary>
    public void Resize(double pixelWidth, double pixelHeight, bool keepScale = true)
    {
        if (pixelWidth < 1 || pixelHeight < 1)
            return;

        if (keepScale && PixelWidth > 1 && PixelHeight > 1)
        {
            double newXMax = XMin + XSpan * pixelWidth / PixelWidth;
            double newYMin = YMax - YSpan * pixelHeight / PixelHeight;
            PixelWidth = pixelWidth;
            PixelHeight = pixelHeight;
            if (Validate(XMin, newXMax, newYMin, YMax) is null)
            {
                XMax = newXMax;
                YMin = newYMin;
            }
        }
        else
        {
            PixelWidth = pixelWidth;
            PixelHeight = pixelHeight;
        }
    }

    public double ToScreenX(double x) => (x - XMin) / XSpan * PixelWidth;
    public double ToScreenY(double y) => PixelHeight - (y - YMin) / YSpan * PixelHeight;
    public double ToWorldX(double screenX) => XMin + screenX / PixelWidth * XSpan;
    public double ToWorldY(double screenY) => YMin + (PixelHeight - screenY) / PixelHeight * YSpan;

    /// <summary>
    /// Масштабування відносно точки екрана (sx; sy): ця точка лишається нерухомою.
    /// factor &lt; 1 — наближення, factor &gt; 1 — віддалення.
    /// </summary>
    public bool Zoom(double factor, double screenX, double screenY)
    {
        if (!(factor > 0) || !double.IsFinite(factor))
            return false;

        double wx = ToWorldX(screenX);
        double wy = ToWorldY(screenY);
        double xMin = wx - (wx - XMin) * factor;
        double xMax = wx + (XMax - wx) * factor;
        double yMin = wy - (wy - YMin) * factor;
        double yMax = wy + (YMax - wy) * factor;

        if (Validate(xMin, xMax, yMin, yMax) is not null)
            return false;

        SetRange(xMin, xMax, yMin, yMax);
        return true;
    }

    /// <summary>Масштабування відносно центру області.</summary>
    public bool ZoomCenter(double factor) => Zoom(factor, PixelWidth / 2, PixelHeight / 2);

    /// <summary>Зсув області на (dx; dy) пікселів (як при перетягуванні мишею).</summary>
    public bool Pan(double dxPixels, double dyPixels)
    {
        double dx = dxPixels / PixelWidth * XSpan;
        double dy = dyPixels / PixelHeight * YSpan;
        double xMin = XMin - dx, xMax = XMax - dx, yMin = YMin + dy, yMax = YMax + dy;

        if (Validate(xMin, xMax, yMin, yMax) is not null)
            return false;

        SetRange(xMin, xMax, yMin, yMax);
        return true;
    }

    /// <summary>
    /// Однаковий масштаб по осях (коло виглядає колом): діапазон x зберігається,
    /// діапазон y підбирається відносно поточного центру.
    /// </summary>
    public void MakeEqualScale()
    {
        if (PixelWidth <= 1 || PixelHeight <= 1)
            return;

        double unitsPerPixel = XSpan / PixelWidth;
        double yCenter = (YMin + YMax) / 2;
        double halfHeight = unitsPerPixel * PixelHeight / 2;
        if (Validate(XMin, XMax, yCenter - halfHeight, yCenter + halfHeight) is null)
            SetRange(XMin, XMax, yCenter - halfHeight, yCenter + halfHeight);
    }
}
