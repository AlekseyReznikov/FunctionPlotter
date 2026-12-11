namespace FunctionPlotter.Core.Numerics;

/// <summary>Вид характерної точки графіка.</summary>
public enum PointKind
{
    Root,
    Minimum,
    Maximum,
    YIntercept,
    Intersection
}

/// <summary>Характерна точка графіка функції.</summary>
public sealed record CharacteristicPoint(PointKind Kind, double X, double Y)
{
    /// <summary>Назва виду точки українською.</summary>
    public string KindName => Kind switch
    {
        PointKind.Root => "Нуль функції",
        PointKind.Minimum => "Мінімум",
        PointKind.Maximum => "Максимум",
        PointKind.YIntercept => "Перетин з Oy",
        PointKind.Intersection => "Перетин графіків",
        _ => Kind.ToString()
    };

    /// <summary>Коротке позначення для підпису на графіку.</summary>
    public string ShortName => Kind switch
    {
        PointKind.Root => "нуль",
        PointKind.Minimum => "min",
        PointKind.Maximum => "max",
        PointKind.YIntercept => "Oy",
        PointKind.Intersection => "перетин",
        _ => Kind.ToString()
    };
}

/// <summary>Парність функції.</summary>
public enum Parity
{
    Unknown,
    Even,
    Odd,
    Neither
}
