using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FunctionPlotter.App.Helpers;
using FunctionPlotter.App.Models;
using FunctionPlotter.Core.Numerics;
using FunctionPlotter.Core.Plotting;

namespace FunctionPlotter.App.Controls;

/// <summary>Аргументи події переміщення курсора над графіком (світові координати).</summary>
public sealed class PlotCursorEventArgs(double? x, double? y) : EventArgs
{
    public double? X { get; } = x;
    public double? Y { get; } = y;
}

/// <summary>Мітка характерної точки на графіку.</summary>
public sealed record PlotMarker(CharacteristicPoint Point, PlotFunction Function);

/// <summary>
/// Полотно для побудови графіків функцій. Відмальовує координатну сітку, осі з підписами,
/// графіки та характерні точки; обробляє події миші та клавіатури:
/// коліщатко — масштабування відносно курсора, перетягування — зсув,
/// подвійний клік — повернення до початкового вигляду, клавіші +/−/стрілки.
/// </summary>
public sealed class PlotCanvas : Canvas
{
    public const double DefaultHalfWidth = 10;

    private static readonly Pen MinorGridPen = CreatePen(Color.FromRgb(0xF0, 0xF0, 0xF0), 1);
    private static readonly Pen MajorGridPen = CreatePen(Color.FromRgb(0xDD, 0xDD, 0xDD), 1);
    private static readonly Pen AxisPen = CreatePen(Color.FromRgb(0x30, 0x30, 0x30), 1.4);
    private static readonly Brush LabelBrush = CreateBrush(Color.FromRgb(0x50, 0x50, 0x50));
    private static readonly Brush LabelBackground = CreateBrush(Color.FromArgb(0xE6, 0xFF, 0xFF, 0xFF));
    private static readonly Typeface LabelTypeface = new("Segoe UI");

    private Point _lastMousePosition;
    private bool _isDragging;
    private bool _initialized;

    public PlotCanvas()
    {
        Background = Brushes.White;
        ClipToBounds = true;
        Focusable = true;
        FocusVisualStyle = null;
        Cursor = Cursors.Cross;
        Viewport.Changed += (_, _) =>
        {
            InvalidateVisual();
            ViewportChanged?.Invoke(this, EventArgs.Empty);
        };
    }

    /// <summary>Видима область координатної площини.</summary>
    public Viewport Viewport { get; } = new(-DefaultHalfWidth, DefaultHalfWidth, -DefaultHalfWidth, DefaultHalfWidth);

    /// <summary>Функції для відображення.</summary>
    public IReadOnlyList<PlotFunction> Functions { get; set; } = [];

    /// <summary>Мітки характерних точок.</summary>
    public IReadOnlyList<PlotMarker> Markers { get; set; } = [];

    /// <summary>Виділена користувачем мітка (показується з підписом координат).</summary>
    public PlotMarker? SelectedMarker { get; set; }

    public bool ShowGrid { get; set; } = true;
    public bool ShowMarkers { get; set; } = true;

    /// <summary>Курсор переміщено над графіком (X/Y = null — курсор вийшов за межі).</summary>
    public event EventHandler<PlotCursorEventArgs>? CursorMoved;

    /// <summary>Змінилася видима область (масштаб або зсув).</summary>
    public event EventHandler? ViewportChanged;

    /// <summary>Користувач клацнув по мітці характерної точки.</summary>
    public event EventHandler<PlotMarker>? MarkerClicked;

    /// <summary>Повертає початковий вигляд: x ∈ [−10; 10], однаковий масштаб осей.</summary>
    public void ResetView()
    {
        Viewport.SetRange(-DefaultHalfWidth, DefaultHalfWidth, -DefaultHalfWidth, DefaultHalfWidth);
        Viewport.MakeEqualScale();
    }

    public void Redraw() => InvalidateVisual();

    #region Відмальовування

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        double w = sizeInfo.NewSize.Width, h = sizeInfo.NewSize.Height;
        if (w < 2 || h < 2)
            return;

        if (!_initialized)
        {
            Viewport.Resize(w, h, keepScale: false);
            Viewport.MakeEqualScale();
            _initialized = true;
        }
        else
        {
            Viewport.Resize(w, h);
            ViewportChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double w = ActualWidth, h = ActualHeight;
        if (w < 2 || h < 2)
            return;

        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));

        double stepX = AxisTicks.NiceStep(Viewport.XSpan, Math.Max(2, w / 90));
        double stepY = AxisTicks.NiceStep(Viewport.YSpan, Math.Max(2, h / 70));

        if (ShowGrid)
            DrawGrid(dc, w, h, stepX, stepY);

        DrawAxes(dc, w, h, stepX, stepY);

        foreach (var function in Functions)
        {
            if (function.IsVisible)
                DrawFunction(dc, function, w, h);
        }

        if (ShowMarkers)
            DrawMarkers(dc, w, h);

        dc.Pop();
    }

    private void DrawGrid(DrawingContext dc, double w, double h, double stepX, double stepY)
    {
        foreach (double x in AxisTicks.Ticks(Viewport.XMin, Viewport.XMax, stepX / 5))
        {
            double sx = Snap(Viewport.ToScreenX(x));
            dc.DrawLine(MinorGridPen, new Point(sx, 0), new Point(sx, h));
        }

        foreach (double y in AxisTicks.Ticks(Viewport.YMin, Viewport.YMax, stepY / 5))
        {
            double sy = Snap(Viewport.ToScreenY(y));
            dc.DrawLine(MinorGridPen, new Point(0, sy), new Point(w, sy));
        }

        foreach (double x in AxisTicks.Ticks(Viewport.XMin, Viewport.XMax, stepX))
        {
            double sx = Snap(Viewport.ToScreenX(x));
            dc.DrawLine(MajorGridPen, new Point(sx, 0), new Point(sx, h));
        }

        foreach (double y in AxisTicks.Ticks(Viewport.YMin, Viewport.YMax, stepY))
        {
            double sy = Snap(Viewport.ToScreenY(y));
            dc.DrawLine(MajorGridPen, new Point(0, sy), new Point(w, sy));
        }
    }

    private void DrawAxes(DrawingContext dc, double w, double h, double stepX, double stepY)
    {
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // Якщо вісь поза видимою областю — підписи притискаються до краю.
        double axisY = Viewport.ToScreenY(0);
        double axisX = Viewport.ToScreenX(0);
        bool xAxisVisible = axisY >= 0 && axisY <= h;
        bool yAxisVisible = axisX >= 0 && axisX <= w;
        double labelY = Math.Clamp(axisY, 0, h - 18);
        double labelX = Math.Clamp(axisX, 0, w);

        if (xAxisVisible)
        {
            double sy = Snap(axisY);
            dc.DrawLine(AxisPen, new Point(0, sy), new Point(w, sy));
            DrawArrow(dc, new Point(w - 1, sy), horizontal: true);
            DrawText(dc, "x", w - 14, sy - 22, pixelsPerDip, 13, bold: true);
        }

        if (yAxisVisible)
        {
            double sx = Snap(axisX);
            dc.DrawLine(AxisPen, new Point(sx, 0), new Point(sx, h));
            DrawArrow(dc, new Point(sx, 1), horizontal: false);
            DrawText(dc, "y", sx + 8, 2, pixelsPerDip, 13, bold: true);
        }

        foreach (double x in AxisTicks.Ticks(Viewport.XMin, Viewport.XMax, stepX))
        {
            if (Math.Abs(x) < stepX * 1e-6)
                continue;
            double sx = Viewport.ToScreenX(x);
            if (xAxisVisible)
                dc.DrawLine(AxisPen, new Point(sx, Snap(axisY) - 3), new Point(sx, Snap(axisY) + 3));
            var text = CreateText(AxisTicks.Format(x, stepX), pixelsPerDip, 11);
            DrawLabel(dc, text, sx - text.Width / 2, labelY + 4);
        }

        foreach (double y in AxisTicks.Ticks(Viewport.YMin, Viewport.YMax, stepY))
        {
            if (Math.Abs(y) < stepY * 1e-6)
                continue;
            double sy = Viewport.ToScreenY(y);
            if (yAxisVisible)
                dc.DrawLine(AxisPen, new Point(Snap(axisX) - 3, sy), new Point(Snap(axisX) + 3, sy));
            var text = CreateText(AxisTicks.Format(y, stepY), pixelsPerDip, 11);
            double tx = labelX + 5 + text.Width > w ? labelX - text.Width - 5 : labelX + 5;
            DrawLabel(dc, text, tx, sy - text.Height / 2);
        }

        if (xAxisVisible && yAxisVisible)
            DrawText(dc, "0", axisX - 12, axisY + 3, pixelsPerDip, 11);
    }

    private void DrawFunction(DrawingContext dc, PlotFunction function, double w, double h)
    {
        int samples = (int)Math.Clamp(w * 1.5, 200, 6000);
        var segments = FunctionSampler.Sample(function.Evaluate, Viewport.XMin, Viewport.XMax, samples,
            Viewport.YSpan);

        // Обмеження екранних координат: дуже великі значення (поблизу полюсів)
        // WPF малює некоректно, а за межами вікна їх однаково не видно.
        double limit = 20 * (w + h);

        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            foreach (var segment in segments)
            {
                if (segment.Count < 2)
                    continue;

                var first = ToScreen(segment[0], limit);
                context.BeginFigure(first, isFilled: false, isClosed: false);
                var points = new List<Point>(segment.Count - 1);
                for (int i = 1; i < segment.Count; i++)
                    points.Add(ToScreen(segment[i], limit));
                context.PolyLineTo(points, isStroked: true, isSmoothJoin: true);
            }
        }

        geometry.Freeze();

        bool highlighted = SelectedMarker?.Function == function;
        var pen = new Pen(function.Brush, highlighted ? 3 : 2.2)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        pen.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    private void DrawMarkers(DrawingContext dc, double w, double h)
    {
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var outline = CreatePen(Colors.White, 1.5);

        foreach (var marker in Markers)
        {
            if (!marker.Function.IsVisible)
                continue;

            var p = new Point(Viewport.ToScreenX(marker.Point.X), Viewport.ToScreenY(marker.Point.Y));
            if (p.X < -10 || p.X > w + 10 || p.Y < -10 || p.Y > h + 10)
                continue;

            bool selected = ReferenceEquals(marker, SelectedMarker) ||
                            (SelectedMarker is not null && SelectedMarker.Point == marker.Point &&
                             SelectedMarker.Function == marker.Function);
            double radius = selected ? 6.5 : 4.5;

            switch (marker.Point.Kind)
            {
                case PointKind.Maximum:
                case PointKind.Minimum:
                    DrawTriangle(dc, p, radius + 1.5, marker.Point.Kind == PointKind.Maximum, marker.Function.Brush,
                        outline);
                    break;
                case PointKind.Intersection:
                    var square = new Rect(p.X - radius, p.Y - radius, 2 * radius, 2 * radius);
                    dc.DrawRectangle(Brushes.Black, outline, square);
                    break;
                default:
                    dc.DrawEllipse(marker.Function.Brush, outline, p, radius, radius);
                    break;
            }

            if (selected)
            {
                string caption = $"{marker.Point.ShortName} ({NumberFormat.Format(marker.Point.X)}; " +
                                 $"{NumberFormat.Format(marker.Point.Y)})";
                var text = CreateText(caption, pixelsPerDip, 12, bold: true);
                double tx = Math.Clamp(p.X + 10, 2, Math.Max(2, w - text.Width - 8));
                double ty = Math.Clamp(p.Y - text.Height - 10, 2, Math.Max(2, h - text.Height - 4));
                var box = new Rect(tx - 4, ty - 2, text.Width + 8, text.Height + 4);
                dc.DrawRoundedRectangle(LabelBackground, CreatePen(marker.Function.Brush, 1), box, 3, 3);
                dc.DrawText(text, new Point(tx, ty));
            }
        }
    }

    private static void DrawTriangle(DrawingContext dc, Point center, double size, bool pointingUp, Brush fill,
        Pen outline)
    {
        double dir = pointingUp ? -1 : 1;
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(center.X, center.Y + dir * size), isFilled: true, isClosed: true);
            ctx.LineTo(new Point(center.X - size, center.Y - dir * size * 0.7), true, false);
            ctx.LineTo(new Point(center.X + size, center.Y - dir * size * 0.7), true, false);
        }

        geometry.Freeze();
        dc.DrawGeometry(fill, outline, geometry);
    }

    private static void DrawArrow(DrawingContext dc, Point tip, bool horizontal)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(tip, isFilled: true, isClosed: true);
            if (horizontal)
            {
                ctx.LineTo(new Point(tip.X - 9, tip.Y - 4), true, false);
                ctx.LineTo(new Point(tip.X - 9, tip.Y + 4), true, false);
            }
            else
            {
                ctx.LineTo(new Point(tip.X - 4, tip.Y + 9), true, false);
                ctx.LineTo(new Point(tip.X + 4, tip.Y + 9), true, false);
            }
        }

        geometry.Freeze();
        dc.DrawGeometry(AxisPen.Brush, null, geometry);
    }

    private Point ToScreen(PlotPoint p, double limit) =>
        new(Math.Clamp(Viewport.ToScreenX(p.X), -limit, limit), Math.Clamp(Viewport.ToScreenY(p.Y), -limit, limit));

    private static FormattedText CreateText(string text, double pixelsPerDip, double size, bool bold = false) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            bold ? new Typeface(LabelTypeface.FontFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal)
                 : LabelTypeface,
            size, LabelBrush, pixelsPerDip);

    private static void DrawText(DrawingContext dc, string text, double x, double y, double pixelsPerDip,
        double size, bool bold = false) =>
        dc.DrawText(CreateText(text, pixelsPerDip, size, bold), new Point(x, y));

    private static void DrawLabel(DrawingContext dc, FormattedText text, double x, double y)
    {
        dc.DrawRectangle(LabelBackground, null, new Rect(x - 1, y, text.Width + 2, text.Height));
        dc.DrawText(text, new Point(x, y));
    }

    /// <summary>Вирівнювання ліній по півпікселю для чіткості.</summary>
    private static double Snap(double v) => Math.Round(v) + 0.5;

    private static Pen CreatePen(Color color, double thickness) => CreatePen(CreateBrush(color), thickness);

    private static Pen CreatePen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }

    private static Brush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    #endregion

    #region Обробка подій миші та клавіатури

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        var p = e.GetPosition(this);
        double factor = e.Delta > 0 ? 0.8 : 1.25;
        Viewport.Zoom(factor, p.X, p.Y);
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();
        var p = e.GetPosition(this);

        if (e.ClickCount == 2)
        {
            ResetView();
            e.Handled = true;
            return;
        }

        var marker = HitTestMarker(p);
        if (marker is not null)
        {
            SelectedMarker = marker;
            MarkerClicked?.Invoke(this, marker);
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        _isDragging = true;
        _lastMousePosition = p;
        CaptureMouse();
        Cursor = Cursors.SizeAll;
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_isDragging)
        {
            _isDragging = false;
            ReleaseMouseCapture();
            Cursor = Cursors.Cross;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = e.GetPosition(this);

        if (_isDragging)
        {
            Viewport.Pan(p.X - _lastMousePosition.X, p.Y - _lastMousePosition.Y);
            _lastMousePosition = p;
        }
        else
        {
            Cursor = HitTestMarker(p) is not null ? Cursors.Hand : Cursors.Cross;
        }

        CursorMoved?.Invoke(this, new PlotCursorEventArgs(Viewport.ToWorldX(p.X), Viewport.ToWorldY(p.Y)));
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        CursorMoved?.Invoke(this, new PlotCursorEventArgs(null, null));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        const double panStep = 40;
        switch (e.Key)
        {
            case Key.Add:
            case Key.OemPlus:
                Viewport.ZoomCenter(0.8);
                break;
            case Key.Subtract:
            case Key.OemMinus:
                Viewport.ZoomCenter(1.25);
                break;
            case Key.Left:
                Viewport.Pan(panStep, 0);
                break;
            case Key.Right:
                Viewport.Pan(-panStep, 0);
                break;
            case Key.Up:
                Viewport.Pan(0, panStep);
                break;
            case Key.Down:
                Viewport.Pan(0, -panStep);
                break;
            case Key.Home:
                ResetView();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private PlotMarker? HitTestMarker(Point p)
    {
        if (!ShowMarkers)
            return null;

        const double radius = 8;
        PlotMarker? best = null;
        double bestDistance = radius;
        foreach (var marker in Markers)
        {
            if (!marker.Function.IsVisible)
                continue;
            double dx = Viewport.ToScreenX(marker.Point.X) - p.X;
            double dy = Viewport.ToScreenY(marker.Point.Y) - p.Y;
            double d = Math.Sqrt(dx * dx + dy * dy);
            if (d <= bestDistance)
            {
                bestDistance = d;
                best = marker;
            }
        }

        return best;
    }

    #endregion
}
