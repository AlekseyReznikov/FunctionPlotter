namespace FunctionPlotter.Core.Parsing;

/// <summary>
/// Синтаксичний аналізатор алгебраїчних виразів.
/// Реалізує алгоритм сортувальної станції (shunting-yard) Е. Дейкстри:
/// інфіксний запис → зворотний польський запис (ЗПЗ, RPN), який потім
/// компілюється у послідовність інструкцій стекової машини.
/// </summary>
public static class ExpressionParser
{
    /// <summary>Позначення унарного мінуса у ЗПЗ.</summary>
    public const string UnaryMinus = "neg";

    /// <summary>Розбирає та компілює вираз. Кидає <see cref="ParseException"/> при помилці.</summary>
    public static CompiledExpression Parse(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            throw new ParseException("Вираз порожній", 0);

        if (source.Length > 1000)
            throw new ParseException("Вираз занадто довгий (більше 1000 символів)", 1000);

        var tokens = Tokenizer.Tokenize(source);
        var withMultiplication = InsertImplicitMultiplication(tokens);
        var rpn = ToReversePolishNotation(withMultiplication, source.Length);
        return CompiledExpression.FromRpn(source, rpn);
    }

    /// <summary>Перевіряє вираз без винятку.</summary>
    public static bool TryParse(string source, out CompiledExpression? expression, out ParseException? error)
    {
        try
        {
            expression = Parse(source);
            error = null;
            return true;
        }
        catch (ParseException ex)
        {
            expression = null;
            error = ex;
            return false;
        }
    }

    /// <summary>
    /// Додає пропущений знак множення: 2x → 2*x, 3(x+1) → 3*(x+1),
    /// (x+1)(x-1) → (x+1)*(x-1), 2sin(x) → 2*sin(x), x pi → x*pi.
    /// </summary>
    internal static List<Token> InsertImplicitMultiplication(IReadOnlyList<Token> tokens)
    {
        var result = new List<Token>(tokens.Count * 2);

        for (int i = 0; i < tokens.Count; i++)
        {
            var current = tokens[i];
            if (i > 0)
            {
                var previous = tokens[i - 1];
                bool previousEndsOperand = previous.Type is TokenType.Number or TokenType.Variable
                    or TokenType.Constant or TokenType.RightParen;
                bool currentStartsOperand = current.Type is TokenType.Number or TokenType.Variable
                    or TokenType.Constant or TokenType.Function or TokenType.LeftParen;

                if (previousEndsOperand && currentStartsOperand)
                {
                    if (previous.Type == TokenType.Number && current.Type == TokenType.Number)
                        throw new ParseException("Між числами пропущено оператор", current.Position);

                    result.Add(new Token(TokenType.Operator, "*", current.Position));
                }
            }

            result.Add(current);
        }

        return result;
    }

    internal static int Precedence(string op) => op switch
    {
        "+" or "-" => 1,
        "*" or "/" => 2,
        UnaryMinus => 3,
        "^" => 4,
        _ => throw new InvalidOperationException($"Невідомий оператор {op}")
    };

    internal static bool IsRightAssociative(string op) => op is "^" or UnaryMinus;

    /// <summary>Алгоритм сортувальної станції з перевіркою синтаксису.</summary>
    internal static List<Token> ToReversePolishNotation(IReadOnlyList<Token> tokens, int sourceLength)
    {
        var output = new List<Token>(tokens.Count);
        var stack = new Stack<Token>();
        bool expectOperand = true; // стан автомата: чекаємо операнд чи оператор

        for (int i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];

            switch (token.Type)
            {
                case TokenType.Number:
                case TokenType.Variable:
                case TokenType.Constant:
                    if (!expectOperand)
                        throw new ParseException($"Пропущено оператор перед «{token.Text}»", token.Position);
                    output.Add(token);
                    expectOperand = false;
                    break;

                case TokenType.Function:
                    if (!expectOperand)
                        throw new ParseException($"Пропущено оператор перед «{token.Text}»", token.Position);
                    if (i + 1 >= tokens.Count || tokens[i + 1].Type != TokenType.LeftParen)
                        throw new ParseException(
                            $"Після функції «{token.Text}» очікується «(» — наприклад, {token.Text}(x)",
                            token.Position + token.Text.Length);
                    stack.Push(token);
                    break;

                case TokenType.LeftParen:
                    if (!expectOperand)
                        throw new ParseException("Пропущено оператор перед «(»", token.Position);
                    stack.Push(token);
                    break;

                case TokenType.RightParen:
                    if (expectOperand)
                        throw new ParseException("Очікується число, змінна або вираз перед «)»", token.Position);

                    while (stack.Count > 0 && stack.Peek().Type != TokenType.LeftParen)
                        output.Add(stack.Pop());

                    if (stack.Count == 0)
                        throw new ParseException("Зайва закриваюча дужка «)»", token.Position);

                    stack.Pop(); // «(»
                    if (stack.Count > 0 && stack.Peek().Type == TokenType.Function)
                        output.Add(stack.Pop());
                    expectOperand = false;
                    break;

                case TokenType.Operator:
                    if (expectOperand)
                    {
                        // Унарні оператори: «-x», «+x», «2^-x», «3*-x».
                        if (token.Text == "-")
                        {
                            stack.Push(new Token(TokenType.Operator, UnaryMinus, token.Position));
                            break;
                        }

                        if (token.Text == "+")
                            break; // унарний плюс нічого не змінює

                        throw new ParseException($"Оператор «{token.Text}» не може стояти тут — бракує лівого операнда",
                            token.Position);
                    }

                    while (stack.Count > 0 && stack.Peek().Type == TokenType.Operator)
                    {
                        string top = stack.Peek().Text;
                        int topPrecedence = Precedence(top);
                        int currentPrecedence = Precedence(token.Text);
                        if (topPrecedence > currentPrecedence ||
                            (topPrecedence == currentPrecedence && !IsRightAssociative(token.Text)))
                        {
                            output.Add(stack.Pop());
                        }
                        else
                        {
                            break;
                        }
                    }

                    stack.Push(token);
                    expectOperand = true;
                    break;

                default:
                    throw new ParseException("Невідома лексема", token.Position);
            }
        }

        if (expectOperand)
            throw new ParseException("Вираз обірвано — очікується число, змінна або вираз", sourceLength);

        while (stack.Count > 0)
        {
            var token = stack.Pop();
            if (token.Type == TokenType.LeftParen)
                throw new ParseException("Не закрито дужку «(»", token.Position);
            output.Add(token);
        }

        return output;
    }
}
