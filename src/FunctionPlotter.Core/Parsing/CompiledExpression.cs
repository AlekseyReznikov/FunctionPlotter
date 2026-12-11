namespace FunctionPlotter.Core.Parsing;

/// <summary>
/// Скомпільований вираз: масив інструкцій стекової машини, отриманий зі ЗПЗ.
/// Обчислення не виділяє пам'яті в купі і не кидає винятків: ділення на нуль
/// дає ±∞, вихід за область визначення — NaN (такі точки графік пропускає).
/// </summary>
public sealed class CompiledExpression
{
    private enum OpCode : byte
    {
        PushConstant,
        LoadX,
        Add,
        Subtract,
        Multiply,
        Divide,
        Power,
        Negate,
        Call
    }

    private readonly record struct Instruction(OpCode Code, double Value = 0, Func<double, double>? Function = null);

    private readonly Instruction[] _program;
    private readonly int _maxStackDepth;

    private CompiledExpression(string source, IReadOnlyList<Token> rpn, Instruction[] program, int maxStackDepth,
        bool dependsOnX)
    {
        Source = source;
        Rpn = rpn;
        _program = program;
        _maxStackDepth = maxStackDepth;
        DependsOnX = dependsOnX;
    }

    /// <summary>Вихідний текст формули.</summary>
    public string Source { get; }

    /// <summary>Вираз у зворотному польському записі.</summary>
    public IReadOnlyList<Token> Rpn { get; }

    /// <summary>ЗПЗ у вигляді рядка, наприклад «x 2 ^ 1 -».</summary>
    public string RpnText => string.Join(" ", Rpn.Select(t => t.Text));

    /// <summary>Чи залежить вираз від змінної x (інакше це константа).</summary>
    public bool DependsOnX { get; }

    internal static CompiledExpression FromRpn(string source, IReadOnlyList<Token> rpn)
    {
        var program = new Instruction[rpn.Count];
        int depth = 0;
        int maxDepth = 0;
        bool dependsOnX = false;

        for (int i = 0; i < rpn.Count; i++)
        {
            var token = rpn[i];
            switch (token.Type)
            {
                case TokenType.Number:
                case TokenType.Constant:
                    program[i] = new Instruction(OpCode.PushConstant, token.Value);
                    depth++;
                    break;

                case TokenType.Variable:
                    program[i] = new Instruction(OpCode.LoadX);
                    dependsOnX = true;
                    depth++;
                    break;

                case TokenType.Function:
                    MathFunctions.TryGetFunction(token.Text, out var function);
                    program[i] = new Instruction(OpCode.Call, 0, function);
                    RequireDepth(depth, 1, token);
                    break;

                case TokenType.Operator:
                    if (token.Text == ExpressionParser.UnaryMinus)
                    {
                        program[i] = new Instruction(OpCode.Negate);
                        RequireDepth(depth, 1, token);
                    }
                    else
                    {
                        var code = token.Text switch
                        {
                            "+" => OpCode.Add,
                            "-" => OpCode.Subtract,
                            "*" => OpCode.Multiply,
                            "/" => OpCode.Divide,
                            "^" => OpCode.Power,
                            _ => throw new ParseException($"Невідомий оператор «{token.Text}»", token.Position)
                        };
                        program[i] = new Instruction(code);
                        RequireDepth(depth, 2, token);
                        depth--;
                    }

                    break;

                default:
                    throw new ParseException("Некоректна структура виразу", token.Position);
            }

            maxDepth = Math.Max(maxDepth, depth);
        }

        if (depth != 1)
            throw new ParseException("Некоректна структура виразу", 0);

        return new CompiledExpression(source, rpn, program, maxDepth, dependsOnX);
    }

    private static void RequireDepth(int depth, int required, Token token)
    {
        if (depth < required)
            throw new ParseException($"Бракує операнда для «{token.Text}»", token.Position);
    }

    /// <summary>Обчислює значення виразу для заданого x.</summary>
    public double Evaluate(double x)
    {
        Span<double> stack = _maxStackDepth <= 128 ? stackalloc double[128] : new double[_maxStackDepth];
        int top = -1;

        foreach (var instruction in _program)
        {
            switch (instruction.Code)
            {
                case OpCode.PushConstant:
                    stack[++top] = instruction.Value;
                    break;
                case OpCode.LoadX:
                    stack[++top] = x;
                    break;
                case OpCode.Add:
                    stack[top - 1] += stack[top];
                    top--;
                    break;
                case OpCode.Subtract:
                    stack[top - 1] -= stack[top];
                    top--;
                    break;
                case OpCode.Multiply:
                    stack[top - 1] *= stack[top];
                    top--;
                    break;
                case OpCode.Divide:
                    stack[top - 1] /= stack[top];
                    top--;
                    break;
                case OpCode.Power:
                    stack[top - 1] = PowerReal(stack[top - 1], stack[top]);
                    top--;
                    break;
                case OpCode.Negate:
                    stack[top] = -stack[top];
                    break;
                case OpCode.Call:
                    stack[top] = instruction.Function!(stack[top]);
                    break;
            }
        }

        return stack[top];
    }

    /// <summary>
    /// Піднесення до степеня з підтримкою від'ємної основи для дробових показників
    /// з непарним знаменником: (-8)^(1/3) = -2, (-8)^(2/3) = 4.
    /// Стандартний Math.Pow у цих випадках повертає NaN.
    /// </summary>
    public static double PowerReal(double baseValue, double exponent)
    {
        double result = Math.Pow(baseValue, exponent);
        if (!double.IsNaN(result) || baseValue >= 0 || double.IsNaN(baseValue) || double.IsNaN(exponent)
            || double.IsInfinity(exponent))
        {
            return result;
        }

        for (int denominator = 3; denominator <= 99; denominator += 2)
        {
            double numerator = exponent * denominator;
            double rounded = Math.Round(numerator);
            if (Math.Abs(numerator - rounded) < 1e-9)
            {
                double magnitude = Math.Pow(-baseValue, exponent);
                bool oddNumerator = ((long)Math.Abs(rounded)) % 2 == 1;
                return oddNumerator ? -magnitude : magnitude;
            }
        }

        return double.NaN;
    }

    public override string ToString() => Source;
}
