using FunctionPlotter.Core.Parsing;

namespace FunctionPlotter.Tests;

public class ParserTests
{
    private static double Eval(string formula, double x = 0) => ExpressionParser.Parse(formula).Evaluate(x);

    [Theory]
    [InlineData("2+3*4", 0, 14)]
    [InlineData("(2+3)*4", 0, 20)]
    [InlineData("10-4-3", 0, 3)]           // лівоасоціативність
    [InlineData("100/10/5", 0, 2)]
    [InlineData("2^3^2", 0, 512)]          // правоасоціативність степеня
    [InlineData("-2^2", 0, -4)]            // унарний мінус слабший за степінь
    [InlineData("2^-1", 0, 0.5)]
    [InlineData("3*-2", 0, -6)]
    [InlineData("--3", 0, 3)]
    [InlineData("+5", 0, 5)]
    [InlineData("x^2-4", 3, 5)]
    [InlineData("2x+1", 2, 5)]             // неявне множення
    [InlineData("3(x+1)", 1, 6)]
    [InlineData("(x+1)(x-1)", 3, 8)]
    [InlineData("2,5x", 2, 5)]             // десяткова кома
    [InlineData(".5*4", 0, 2)]
    [InlineData("1e3", 0, 1000)]
    [InlineData("2.5E-1", 0, 0.25)]
    [InlineData("2e", 0, 2 * Math.E)]      // 2 * e, а не експонента
    [InlineData("[x+1]*2", 1, 4)]
    [InlineData("x : 2", 6, 3)]
    public void Evaluates_arithmetic_correctly(string formula, double x, double expected)
    {
        Assert.Equal(expected, Eval(formula, x), 10);
    }

    [Theory]
    [InlineData("sin(pi/2)", 1)]
    [InlineData("cos(0)", 1)]
    [InlineData("tg(pi/4)", 1)]
    [InlineData("ln(e)", 1)]
    [InlineData("lg(1000)", 3)]
    [InlineData("log2(8)", 3)]
    [InlineData("sqrt(16)", 4)]
    [InlineData("cbrt(-27)", -3)]
    [InlineData("abs(-7)", 7)]
    [InlineData("exp(0)", 1)]
    [InlineData("2sin(pi/6)", 1)]
    [InlineData("SIN(PI/2)", 1)]
    [InlineData("π", Math.PI)]
    [InlineData("sign(-5)", -1)]
    [InlineData("floor(2.7)", 2)]
    [InlineData("round(2.5)", 3)]
    public void Evaluates_functions_and_constants(string formula, double expected)
    {
        Assert.Equal(expected, Eval(formula), 10);
    }

    [Fact]
    public void Negative_base_with_odd_root_exponent()
    {
        Assert.Equal(-2, Eval("x^(1/3)", -8), 10);
        Assert.Equal(4, Eval("x^(2/3)", -8), 10);
        Assert.True(double.IsNaN(Eval("x^(1/2)", -4)));
    }

    [Fact]
    public void Division_by_zero_and_domain_errors_do_not_throw()
    {
        Assert.True(double.IsPositiveInfinity(Eval("1/x", 0)));
        Assert.True(double.IsNaN(Eval("sqrt(x)", -1)));
        Assert.True(double.IsNaN(Eval("ln(x)", -1)));
    }

    [Theory]
    [InlineData("x^2-4", "x 2 ^ 4 -")]
    [InlineData("2+3*4", "2 3 4 * +")]
    [InlineData("-x^2", "x 2 ^ neg")]
    [InlineData("sin(x)+1", "x sin 1 +")]
    [InlineData("2x", "2 x *")]
    public void Produces_reverse_polish_notation(string formula, string rpn)
    {
        Assert.Equal(rpn, ExpressionParser.Parse(formula).RpnText);
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("   ", 0)]
    [InlineData("2+", 2)]
    [InlineData("*2", 0)]
    [InlineData("(x+1", 0)]
    [InlineData("x+1)", 3)]
    [InlineData("()", 1)]
    [InlineData("sin x", 3)]
    [InlineData("foo(x)", 0)]
    [InlineData("2 3", 2)]
    [InlineData("x # 2", 2)]
    [InlineData("1.2.3", 3)]
    [InlineData("2.", 2)]
    [InlineData("sin()", 4)]
    public void Reports_syntax_errors_with_position(string formula, int position)
    {
        var ex = Assert.Throws<ParseException>(() => ExpressionParser.Parse(formula));
        Assert.Equal(position, ex.Position);
        Assert.False(string.IsNullOrWhiteSpace(ex.Message));
    }

    [Fact]
    public void Unknown_identifier_suggests_missing_multiplication()
    {
        var ex = Assert.Throws<ParseException>(() => ExpressionParser.Parse("xsin(x)"));
        Assert.Contains("*", ex.Message);
    }

    [Fact]
    public void Detects_dependence_on_x()
    {
        Assert.True(ExpressionParser.Parse("x+1").DependsOnX);
        Assert.False(ExpressionParser.Parse("2*pi").DependsOnX);
    }

    [Fact]
    public void TryParse_returns_error_instead_of_throwing()
    {
        Assert.False(ExpressionParser.TryParse("2+*3", out var expression, out var error));
        Assert.Null(expression);
        Assert.NotNull(error);
    }
}
