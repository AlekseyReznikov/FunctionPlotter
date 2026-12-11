using System.Windows.Media;
using FunctionPlotter.App.Helpers;
using FunctionPlotter.Core.Numerics;

namespace FunctionPlotter.App.Models;

/// <summary>Рядок таблиці характерних точок.</summary>
public sealed class PointRow
{
    public PointRow(PlotFunction function, CharacteristicPoint point, string? functionName = null)
    {
        Function = function;
        Point = point;
        FunctionName = functionName ?? function.DisplayName;
    }

    public PlotFunction Function { get; }
    public CharacteristicPoint Point { get; }
    public string FunctionName { get; }
    public Brush Brush => Function.Brush;
    public string Kind => Point.KindName;
    public string X => NumberFormat.Format(Point.X);
    public string Y => NumberFormat.Format(Point.Y);
}
