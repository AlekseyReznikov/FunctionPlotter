using FunctionPlotter.Core.Parsing;
using FunctionPlotter.Core.Plotting;

namespace FunctionPlotter.Tests;

public class PlottingTests
{
    private static Func<double, double> F(string formula) => ExpressionParser.Parse(formula).Evaluate;

    [Fact]
    public void Continuous_function_is_one_segment()
    {
        var segments = FunctionSampler.Sample(F("sin(x)"), -10, 10, 1000, 20);
        Assert.Single(segments);
        Assert.Equal(1000, segments[0].Count);
    }

    [Fact]
    public void Hyperbola_is_split_at_pole()
    {
        var segments = FunctionSampler.Sample(F("1/x"), -10, 10, 1001, 20);
        Assert.Equal(2, segments.Count);
        Assert.True(segments[0].All(p => p.X < 0));
        Assert.True(segments[1].All(p => p.X >= 0));
    }

    [Fact]
    public void Tangent_is_split_into_branches()
    {
        var segments = FunctionSampler.Sample(F("tan(x)"), -5, 5, 2000, 20);
        Assert.Equal(5, segments.Count); // розриви в −3π/2, −π/2, π/2, 3π/2 → 5 гілок
    }

    [Fact]
    public void Steep_but_continuous_function_is_not_split()
    {
        var segments = FunctionSampler.Sample(F("atan(1000x)"), -1, 1, 400, 4);
        Assert.Single(segments);
    }

    [Fact]
    public void Domain_edge_is_refined()
    {
        var segments = FunctionSampler.Sample(F("sqrt(x)"), -1.001, 4, 200, 5);
        var segment = Assert.Single(segments);
        Assert.True(segment[0].X < 1e-6, "Графік sqrt(x) має починатися майже в точці 0");
    }

    [Fact]
    public void Viewport_converts_coordinates_both_ways()
    {
        var v = new Viewport(-10, 10, -5, 5);
        v.Resize(400, 200, keepScale: false);
        Assert.Equal(200, v.ToScreenX(0), 10);
        Assert.Equal(100, v.ToScreenY(0), 10);
        Assert.Equal(0, v.ToScreenY(5), 10);
        Assert.Equal(3.5, v.ToWorldX(v.ToScreenX(3.5)), 10);
        Assert.Equal(-2.25, v.ToWorldY(v.ToScreenY(-2.25)), 10);
    }

    [Fact]
    public void Zoom_keeps_point_under_cursor()
    {
        var v = new Viewport(-10, 10, -10, 10);
        v.Resize(500, 500, keepScale: false);
        double wx = v.ToWorldX(125), wy = v.ToWorldY(300);
        Assert.True(v.Zoom(0.5, 125, 300));
        Assert.Equal(wx, v.ToWorldX(125), 10);
        Assert.Equal(wy, v.ToWorldY(300), 10);
        Assert.Equal(10, v.XSpan, 10);
    }

    [Fact]
    public void Pan_moves_view()
    {
        var v = new Viewport(-10, 10, -10, 10);
        v.Resize(200, 200, keepScale: false);
        v.Pan(100, 0); // перетягування вправо на півекрана
        Assert.Equal(-20, v.XMin, 10);
        Assert.Equal(0, v.XMax, 10);
    }

    [Fact]
    public void Validate_rejects_bad_ranges()
    {
        Assert.NotNull(Viewport.Validate(5, 1, 0, 1));
        Assert.NotNull(Viewport.Validate(0, 1e-9, 0, 1));
        Assert.NotNull(Viewport.Validate(double.NaN, 1, 0, 1));
        Assert.Null(Viewport.Validate(-10, 10, -5, 5));
    }

    [Theory]
    [InlineData(20, 10, 2)]
    [InlineData(1, 10, 0.1)]
    [InlineData(100, 4, 20)]
    [InlineData(7, 10, 0.5)]
    public void Nice_step_is_1_2_5(double span, double count, double expected)
    {
        Assert.Equal(expected, AxisTicks.NiceStep(span, count), 10);
    }
}
