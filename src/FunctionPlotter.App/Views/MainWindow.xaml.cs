using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FunctionPlotter.App.Controls;
using FunctionPlotter.App.Helpers;
using FunctionPlotter.App.Models;
using FunctionPlotter.Core.Numerics;
using FunctionPlotter.Core.Parsing;
using FunctionPlotter.Core.Plotting;
using Microsoft.Win32;

namespace FunctionPlotter.App.Views;

/// <summary>
/// Головне вікно програми. Логіка побудована на обробниках подій (подійно-орієнтований підхід):
/// введення формули, кнопки, меню, події полотна графіка (масштаб, зсув, клік по точці).
/// </summary>
public partial class MainWindow : Window
{
    public const int MaxFunctions = 10;
    private const int MaxMarkersPerFunction = 200;

    private static readonly Color[] Palette =
    [
        Color.FromRgb(0x1E, 0x63, 0xC4), // синій
        Color.FromRgb(0xD3, 0x2F, 0x2F), // червоний
        Color.FromRgb(0x2E, 0x7D, 0x32), // зелений
        Color.FromRgb(0x8E, 0x24, 0xAA), // фіолетовий
        Color.FromRgb(0xEF, 0x6C, 0x00), // помаранчевий
        Color.FromRgb(0x00, 0x83, 0x8F), // бірюзовий
        Color.FromRgb(0x6D, 0x4C, 0x41), // коричневий
        Color.FromRgb(0xC2, 0x18, 0x5B), // малиновий
        Color.FromRgb(0x45, 0x5A, 0x64), // сірий
        Color.FromRgb(0x9E, 0x9D, 0x24)  // оливковий
    ];

    private static readonly (string Title, string Formula)[] Examples =
    [
        ("Лінійна функція", "2x + 1"),
        ("Квадратична функція (парабола)", "x^2 - 2x - 3"),
        ("Кубічна парабола", "x^3 - 3x"),
        ("Гіпербола", "1/x"),
        ("Синусоїда", "sin(x)"),
        ("Косинусоїда", "cos(x)"),
        ("Тангенсоїда", "tan(x)"),
        ("Показникова функція", "exp(x)"),
        ("Логарифмічна функція", "ln(x)"),
        ("Квадратний корінь", "sqrt(x)"),
        ("Модуль", "abs(x) - 2"),
        ("Затухаючі коливання", "exp(-x/5)*sin(2x)"),
        ("Функція sin(x)/x", "sin(x)/x"),
        ("Степінь з дробовим показником", "x^(2/3)"),
        ("Дробово-раціональна функція", "(x^2 - 1)/(x^2 - 4)")
    ];

    private readonly ObservableCollection<PlotFunction> _functions = [];
    private readonly ObservableCollection<PointRow> _points = [];
    private readonly DispatcherTimer _analysisTimer;
    private PlotFunction? _editingFunction;
    private bool _suppressSelection;

    public MainWindow()
    {
        InitializeComponent();

        FunctionsList.ItemsSource = _functions;
        PointsList.ItemsSource = _points;
        Plot.Functions = _functions;

        Plot.ViewportChanged += OnPlotViewportChanged;
        Plot.CursorMoved += OnPlotCursorMoved;
        Plot.MarkerClicked += OnPlotMarkerClicked;

        _analysisTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _analysisTimer.Tick += (_, _) =>
        {
            _analysisTimer.Stop();
            RunAnalysis();
        };

        BuildExamplesMenu();
        UpdateRangeDisplay();
        UpdateFunctionListState();

        PreviewKeyDown += OnWindowPreviewKeyDown;
        Loaded += (_, _) => FormulaBox.Focus();
    }

    #region Введення та керування функціями

    private void OnFormulaTextChanged(object sender, TextChangedEventArgs e)
    {
        string text = FormulaBox.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            HideFormulaError();
            FormulaRpn.Visibility = Visibility.Collapsed;
            return;
        }

        if (ExpressionParser.TryParse(text, out var expression, out var error))
        {
            HideFormulaError();
            FormulaRpn.Text = "Зворотний польський запис: " + expression!.RpnText;
            FormulaRpn.Visibility = Visibility.Visible;
        }
        else
        {
            ShowFormulaError(error!);
            FormulaRpn.Visibility = Visibility.Collapsed;
        }
    }

    private void OnFormulaKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AddOrUpdateFunction();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _editingFunction is not null)
        {
            CancelEditing();
            e.Handled = true;
        }
    }

    private void OnAddClick(object sender, RoutedEventArgs e) => AddOrUpdateFunction();

    private void AddOrUpdateFunction()
    {
        string text = FormulaBox.Text.Trim();

        if (!ExpressionParser.TryParse(text, out var expression, out var error))
        {
            ShowFormulaError(error!);
            FormulaBox.Focus();
            FormulaBox.CaretIndex = Math.Clamp(error!.Position, 0, FormulaBox.Text.Length);
            SetStatus("Формулу не побудовано: " + error.Message);
            return;
        }

        if (_editingFunction is not null)
        {
            int index = _functions.IndexOf(_editingFunction);
            var updated = new PlotFunction(expression!, _editingFunction.Color);
            if (index >= 0)
                _functions[index] = updated;
            else
                _functions.Add(updated);
            SetStatus($"Графік змінено: {updated.DisplayName}");
            CancelEditing();
        }
        else
        {
            string normalized = Normalize(text);
            if (_functions.Any(f => Normalize(f.Expression.Source) == normalized))
            {
                SetStatus("Такий графік уже побудовано.");
                return;
            }

            if (_functions.Count >= MaxFunctions)
            {
                MessageBox.Show(this, $"Одночасно можна будувати не більше {MaxFunctions} графіків.\n" +
                                      "Видаліть непотрібні графіки.", "Обмеження",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var function = new PlotFunction(expression!, NextColor());
            _functions.Add(function);
            FormulaBox.Clear();
            SetStatus($"Побудовано: {function.DisplayName}");
        }

        OnFunctionsChanged();
    }

    private void OnRemoveFunctionClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not PlotFunction function)
            return;

        if (ReferenceEquals(function, _editingFunction))
            CancelEditing();

        _functions.Remove(function);
        SetStatus($"Видалено: {function.DisplayName}");
        OnFunctionsChanged();
    }

    private void OnEditFunctionClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not PlotFunction function)
            return;

        _editingFunction = function;
        FormulaBox.Text = function.Expression.Source;
        FormulaBox.Focus();
        FormulaBox.SelectAll();
        AddButton.Content = "Зберегти зміни";
        SetStatus("Редагування формули. Enter — зберегти, Esc — скасувати.");
    }

    private void CancelEditing()
    {
        _editingFunction = null;
        AddButton.Content = "Побудувати";
        FormulaBox.Clear();
    }

    private void OnVisibilityChanged(object sender, RoutedEventArgs e) => OnFunctionsChanged();

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        if (_functions.Count == 0)
            return;

        var answer = MessageBox.Show(this, "Видалити всі графіки?", "Підтвердження",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;

        CancelEditing();
        _functions.Clear();
        SetStatus("Усі графіки видалено.");
        OnFunctionsChanged();
    }

    private void OnFunctionsChanged()
    {
        UpdateFunctionListState();
        Plot.SelectedMarker = null;
        Plot.Redraw();
        RunAnalysis();
    }

    private void UpdateFunctionListState() =>
        NoFunctionsText.Visibility = _functions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    private Color NextColor()
    {
        // Перший колір палітри, який ще не використано.
        foreach (var color in Palette)
        {
            if (_functions.All(f => f.Color != color))
                return color;
        }

        return Palette[_functions.Count % Palette.Length];
    }

    private static string Normalize(string s) => new string(s.Where(c => !char.IsWhiteSpace(c)).ToArray())
        .ToLowerInvariant();

    private void ShowFormulaError(ParseException error)
    {
        FormulaError.Text = error.UserMessage;
        FormulaError.Visibility = Visibility.Visible;
        FormulaBox.BorderBrush = Brushes.IndianRed;
    }

    private void HideFormulaError()
    {
        FormulaError.Visibility = Visibility.Collapsed;
        FormulaBox.ClearValue(Control.BorderBrushProperty);
    }

    #endregion

    #region Дослідження функцій і таблиця точок

    /// <summary>Пошук характерних точок усіх видимих функцій на поточному відрізку [Xmin; Xmax].</summary>
    private void RunAnalysis()
    {
        var viewport = Plot.Viewport;
        double a = viewport.XMin, b = viewport.XMax;

        var rows = new List<PointRow>();
        var markers = new List<PlotMarker>();
        var properties = new StringBuilder();
        var visible = _functions.Where(f => f.IsVisible).ToList();

        foreach (var function in visible)
        {
            try
            {
                var analysis = FunctionAnalyzer.Analyze(function.Evaluate, a, b);
                function.Analysis = analysis;

                var points = analysis.AllPoints;
                foreach (var point in points.Take(MaxMarkersPerFunction))
                {
                    rows.Add(new PointRow(function, point));
                    markers.Add(new PlotMarker(point, function));
                }

                properties.AppendLine($"{function.DisplayName}");
                properties.AppendLine($"   • {analysis.ParityText}; нулів: {analysis.Roots.Count}; " +
                                      $"мінімумів: {analysis.Minima.Count}; максимумів: {analysis.Maxima.Count}");
                if (points.Count > MaxMarkersPerFunction)
                    properties.AppendLine($"   • показано перші {MaxMarkersPerFunction} точок — наблизьте графік");
            }
            catch (Exception ex) when (ex is ArgumentException or ArithmeticException)
            {
                properties.AppendLine($"{function.DisplayName}: дослідження неможливе ({ex.Message})");
            }
        }

        if (IntersectionsMenuItem.IsChecked)
        {
            for (int i = 0; i < visible.Count; i++)
            {
                for (int j = i + 1; j < visible.Count; j++)
                {
                    var f = visible[i];
                    var g = visible[j];
                    var intersections = FunctionAnalyzer.FindIntersections(f.Evaluate, g.Evaluate, a, b);
                    string name = $"{f.Expression.Source}  ∩  {g.Expression.Source}";
                    foreach (var point in intersections.Take(MaxMarkersPerFunction))
                    {
                        rows.Add(new PointRow(f, point, name));
                        markers.Add(new PlotMarker(point, f));
                    }
                }
            }
        }

        var previouslySelected = Plot.SelectedMarker;

        _suppressSelection = true;
        _points.Clear();
        foreach (var row in rows)
            _points.Add(row);

        // Відновлення виділення після перерахунку (наприклад, після зсуву графіка).
        Plot.SelectedMarker = null;
        if (previouslySelected is not null)
        {
            var match = rows.FirstOrDefault(r => r.Function == previouslySelected.Function &&
                                                 r.Point.Kind == previouslySelected.Point.Kind &&
                                                 Math.Abs(r.Point.X - previouslySelected.Point.X) <= 1e-6 * (b - a));
            if (match is not null)
            {
                PointsList.SelectedItem = match;
                Plot.SelectedMarker = markers.FirstOrDefault(m => m.Point == match.Point && m.Function == match.Function);
            }
        }

        _suppressSelection = false;

        Plot.Markers = markers;
        PropertiesText.Text = properties.Length > 0 ? properties.ToString().TrimEnd() : "—";
        Plot.Redraw();
    }

    private void OnPointSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelection || PointsList.SelectedItem is not PointRow row)
            return;

        var marker = Plot.Markers.FirstOrDefault(m => m.Point == row.Point && m.Function == row.Function)
                     ?? new PlotMarker(row.Point, row.Function);
        Plot.SelectedMarker = marker;

        // Якщо точка поза екраном по вертикалі — центруємо на ній вигляд.
        var v = Plot.Viewport;
        if (row.Point.Y < v.YMin || row.Point.Y > v.YMax || row.Point.X < v.XMin || row.Point.X > v.XMax)
        {
            double halfX = v.XSpan / 2, halfY = v.YSpan / 2;
            if (Viewport.Validate(row.Point.X - halfX, row.Point.X + halfX, row.Point.Y - halfY,
                    row.Point.Y + halfY) is null)
            {
                v.SetRange(row.Point.X - halfX, row.Point.X + halfX, row.Point.Y - halfY, row.Point.Y + halfY);
            }
        }

        Plot.Redraw();
        SetStatus($"{row.Kind}: x = {row.X}; y = {row.Y} ({row.FunctionName})");
    }

    private void OnPlotMarkerClicked(object? sender, PlotMarker marker)
    {
        var row = _points.FirstOrDefault(r => r.Point == marker.Point && r.Function == marker.Function);
        if (row is null)
            return;

        _suppressSelection = true;
        PointsList.SelectedItem = row;
        PointsList.ScrollIntoView(row);
        _suppressSelection = false;
        SetStatus($"{row.Kind}: x = {row.X}; y = {row.Y} ({row.FunctionName})");
    }

    #endregion

    #region Видима область

    private void OnPlotViewportChanged(object? sender, EventArgs e)
    {
        UpdateRangeDisplay();
        _analysisTimer.Stop();
        _analysisTimer.Start(); // відкладений перерахунок, поки користувач крутить коліщатко
    }

    private void OnPlotCursorMoved(object? sender, PlotCursorEventArgs e)
    {
        CursorText.Text = e.X is { } x && e.Y is { } y
            ? $"x = {x:0.####}; y = {y:0.####}"
            : "x = —; y = —";
    }

    private void UpdateRangeDisplay()
    {
        var v = Plot.Viewport;
        XMinBox.Text = NumberFormat.Format(v.XMin);
        XMaxBox.Text = NumberFormat.Format(v.XMax);
        YMinBox.Text = NumberFormat.Format(v.YMin);
        YMaxBox.Text = NumberFormat.Format(v.YMax);
        RangeText.Text = $"x ∈ [{NumberFormat.Format(v.XMin)}; {NumberFormat.Format(v.XMax)}],  " +
                         $"y ∈ [{NumberFormat.Format(v.YMin)}; {NumberFormat.Format(v.YMax)}]";
        RangeError.Visibility = Visibility.Collapsed;
    }

    private void OnApplyRangeClick(object sender, RoutedEventArgs e) => ApplyRange();

    private void OnRangeKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        ApplyRange();
        e.Handled = true;
    }

    private void ApplyRange()
    {
        var boxes = new[] { XMinBox, XMaxBox, YMinBox, YMaxBox };
        var values = new double[4];
        for (int i = 0; i < boxes.Length; i++)
        {
            if (!NumberFormat.TryParse(boxes[i].Text, out values[i]))
            {
                ShowRangeError($"Некоректне число: «{boxes[i].Text}».");
                boxes[i].Focus();
                boxes[i].SelectAll();
                return;
            }
        }

        string? error = Viewport.Validate(values[0], values[1], values[2], values[3]);
        if (error is not null)
        {
            ShowRangeError(error);
            return;
        }

        Plot.Viewport.SetRange(values[0], values[1], values[2], values[3]);
        SetStatus("Межі області застосовано.");
    }

    private void ShowRangeError(string message)
    {
        RangeError.Text = message;
        RangeError.Visibility = Visibility.Visible;
    }

    private void OnResetViewClick(object sender, RoutedEventArgs e) => Plot.ResetView();
    private void OnZoomInClick(object sender, RoutedEventArgs e) => Plot.Viewport.ZoomCenter(0.8);
    private void OnZoomOutClick(object sender, RoutedEventArgs e) => Plot.Viewport.ZoomCenter(1.25);
    private void OnEqualScaleClick(object sender, RoutedEventArgs e) => Plot.Viewport.MakeEqualScale();

    private void OnViewOptionChanged(object sender, RoutedEventArgs e)
    {
        Plot.ShowGrid = GridMenuItem.IsChecked;
        Plot.ShowMarkers = MarkersMenuItem.IsChecked;
        RunAnalysis();
    }

    #endregion

    #region Меню, експорт, довідка

    private void BuildExamplesMenu()
    {
        foreach (var (title, formula) in Examples)
        {
            var item = new MenuItem { Header = $"{title}:  y = {formula}", Tag = formula };
            item.Click += (_, _) =>
            {
                CancelEditing();
                FormulaBox.Text = formula;
                AddOrUpdateFunction();
            };
            ExamplesMenu.Items.Add(item);
        }
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
        {
            OnExportPngClick(sender, e);
            e.Handled = true;
        }
    }

    private void OnExportPngClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Збереження графіка",
            Filter = "Зображення PNG (*.png)|*.png",
            FileName = "графік.png"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            int width = (int)Math.Ceiling(Plot.ActualWidth);
            int height = (int)Math.Ceiling(Plot.ActualHeight);
            const double scale = 2; // подвійна роздільність для чіткості у звіті

            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen())
            {
                context.PushTransform(new ScaleTransform(scale, scale));
                context.DrawRectangle(new VisualBrush(Plot), null, new Rect(0, 0, width, height));
            }

            var bitmap = new RenderTargetBitmap((int)(width * scale), (int)(height * scale), 96, 96,
                PixelFormats.Pbgra32);
            bitmap.Render(visual);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(dialog.FileName);
            encoder.Save(stream);
            SetStatus($"Графік збережено: {dialog.FileName}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Не вдалося зберегти файл:\n" + ex.Message, "Помилка",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnExportCsvClick(object sender, RoutedEventArgs e)
    {
        if (_points.Count == 0)
        {
            MessageBox.Show(this, "Таблиця характерних точок порожня.", "Експорт",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Збереження таблиці точок",
            Filter = "Таблиця CSV (*.csv)|*.csv",
            FileName = "характерні точки.csv"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("Функція;Тип точки;x;y");
            foreach (var row in _points)
                sb.AppendLine($"{row.FunctionName};{row.Kind};{row.X};{row.Y}");
            File.WriteAllText(dialog.FileName, sb.ToString(), Encoding.UTF8);
            SetStatus($"Таблицю збережено: {dialog.FileName}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Не вдалося зберегти файл:\n" + ex.Message, "Помилка",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnHelpExecuted(object sender, ExecutedRoutedEventArgs e)
    {
        var help = new HelpWindow { Owner = this };
        help.Show();
    }

    private void OnAboutClick(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(this,
            "Побудова графіків функцій, версія 1.0\n\n" +
            "Навчальна програма для побудови та дослідження графіків функцій однієї змінної.\n\n" +
            "Курсовий проєкт з дисципліни «Інструментальні засоби візуального програмування».\n" +
            "Виконав: здобувач освіти групи ІПЗ-42 Резніков Олексій Сергійович.\n" +
            "Керівник: Ольга КУЗЬМИЧ.\n\n" +
            "Голосіївський економіко-правовий фаховий коледж, 2026.",
            "Про програму", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void OnExitClick(object sender, RoutedEventArgs e) => Close();

    private void SetStatus(string message) => StatusText.Text = message;

    #endregion
}
