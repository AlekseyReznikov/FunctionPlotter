using FunctionPlotter.Core.Numerics;
using FunctionPlotter.Core.Parsing;

namespace FunctionPlotter.Tests;

public class AnalyzerTests
{
    private static Func<double, double> F(string formula) => ExpressionParser.Parse(formula).Evaluate;

    [Fact]
    public void Finds_roots_of_quadratic()
    {
        var roots = FunctionAnalyzer.FindRoots(F("x^2 - 2x - 3"), -10, 10);
        Assert.Equal(2, roots.Count);
        Assert.Equal(-1, roots[0], 8);
        Assert.Equal(3, roots[1], 8);
    }

    [Fact]
    public void Finds_roots_of_sine()
    {
        var roots = FunctionAnalyzer.FindRoots(F("sin(x)"), -7, 7);
        Assert.Equal(5, roots.Count); // −2π, −π, 0, π, 2π
        Assert.Equal(-2 * Math.PI, roots[0], 8);
        Assert.Equal(Math.PI, roots[3], 8);
    }

    [Fact]
    public void Pole_is_not_a_root()
    {
        Assert.Empty(FunctionAnalyzer.FindRoots(F("1/x"), -5, 5));
        var tanRoots = FunctionAnalyzer.FindRoots(F("tan(x)"), -2, 2);
        Assert.Single(tanRoots); // лише x = 0, а не ±π/2
        Assert.Equal(0, tanRoots[0], 8);
    }

    [Fact]
    public void Double_root_is_found_through_extremum()
    {
        var result = FunctionAnalyzer.Analyze(F("(x-2)^2"), -10, 10);
        Assert.Single(result.Roots);
        Assert.Equal(2, result.Roots[0].X, 5);
    }

    [Fact]
    public void Finds_extrema_of_cubic()
    {
        var result = FunctionAnalyzer.Analyze(F("x^3 - 3x"), -10, 10);
        var max = Assert.Single(result.Maxima);
        var min = Assert.Single(result.Minima);
        Assert.Equal(-1, max.X, 5);
        Assert.Equal(2, max.Y, 8);
        Assert.Equal(1, min.X, 5);
        Assert.Equal(-2, min.Y, 8);
    }

    [Fact]
    public void Finds_minimum_of_abs()
    {
        var result = FunctionAnalyzer.Analyze(F("abs(x - 1) - 2"), -10, 10);
        var min = Assert.Single(result.Minima);
        Assert.Equal(1, min.X, 5);
        Assert.Equal(-2, min.Y, 5);
    }

    [Fact]
    public void No_false_extrema_near_poles()
    {
        var result = FunctionAnalyzer.Analyze(F("tan(x)"), -4, 4);
        Assert.Empty(result.Minima);
        Assert.Empty(result.Maxima);

        var hyperbola = FunctionAnalyzer.Analyze(F("1/x^2"), -3, 3);
        Assert.Empty(hyperbola.Maxima);
    }

    [Fact]
    public void Finds_y_intercept()
    {
        var result = FunctionAnalyzer.Analyze(F("x^2 + 3"), -5, 5);
        Assert.NotNull(result.YIntercept);
        Assert.Equal(3, result.YIntercept!.Y, 10);

        Assert.Null(FunctionAnalyzer.Analyze(F("ln(x)"), -5, 5).YIntercept);
    }

    [Theory]
    [InlineData("x^2", Parity.Even)]
    [InlineData("cos(x)", Parity.Even)]
    [InlineData("x^3", Parity.Odd)]
    [InlineData("sin(x)", Parity.Odd)]
    [InlineData("x^2 + x", Parity.Neither)]
    [InlineData("sqrt(x)", Parity.Neither)]
    public void Determines_parity(string formula, Parity expected)
    {
        Assert.Equal(expected, FunctionAnalyzer.DetermineParity(F(formula), 10));
    }

    [Fact]
    public void Finds_intersections_of_two_graphs()
    {
        var points = FunctionAnalyzer.FindIntersections(F("x^2"), F("x + 2"), -10, 10);
        Assert.Equal(2, points.Count);
        Assert.Equal(-1, points[0].X, 8);
        Assert.Equal(1, points[0].Y, 8);
        Assert.Equal(2, points[1].X, 8);
        Assert.Equal(4, points[1].Y, 8);
    }

    [Fact]
    public void Finds_tangency_point()
    {
        // Пряма y = 2x − 1 дотикається параболи y = x² у точці (1; 1).
        var points = FunctionAnalyzer.FindIntersections(F("x^2"), F("2x - 1"), -10, 10);
        var p = Assert.Single(points);
        Assert.Equal(1, p.X, 4);
    }

    [Fact]
    public void Invalid_interval_throws()
    {
        Assert.Throws<ArgumentException>(() => FunctionAnalyzer.Analyze(F("x"), 5, 1));
    }
}
