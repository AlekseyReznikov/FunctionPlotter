using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using FunctionPlotter.Core.Numerics;
using FunctionPlotter.Core.Parsing;

namespace FunctionPlotter.App.Models;

/// <summary>Функція, додана користувачем на графік.</summary>
public sealed class PlotFunction : INotifyPropertyChanged
{
    private bool _isVisible = true;

    public PlotFunction(CompiledExpression expression, Color color)
    {
        Expression = expression;
        Color = color;
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        Brush = brush;
    }

    public CompiledExpression Expression { get; }
    public Color Color { get; }
    public Brush Brush { get; }

    public string DisplayName => "y = " + Expression.Source;

    /// <summary>Результат останнього дослідження у видимій області.</summary>
    public AnalysisResult? Analysis { get; set; }

    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (_isVisible == value) return;
            _isVisible = value;
            OnPropertyChanged();
        }
    }

    public double Evaluate(double x) => Expression.Evaluate(x);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
