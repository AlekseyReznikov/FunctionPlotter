using System.Globalization;

namespace FunctionPlotter.Core.Parsing;

/// <summary>
/// Лексичний аналізатор: перетворює рядок формули на послідовність лексем.
/// Підтримує десяткову крапку і кому (2.5 та 2,5), експоненційний запис (1e-3),
/// символи «×», «·», «÷», «−» та квадратні дужки як синоніми круглих.
/// </summary>
public static class Tokenizer
{
    public static IReadOnlyList<Token> Tokenize(string input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var tokens = new List<Token>();
        int i = 0;

        while (i < input.Length)
        {
            char c = input[i];

            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (char.IsDigit(c) || (IsDecimalSeparator(c) && i + 1 < input.Length && char.IsDigit(input[i + 1])))
            {
                tokens.Add(ReadNumber(input, ref i));
                continue;
            }

            if (char.IsLetter(c))
            {
                tokens.Add(ReadIdentifier(input, ref i));
                continue;
            }

            switch (c)
            {
                case '+':
                case '-':
                case '*':
                case '/':
                case '^':
                    tokens.Add(new Token(TokenType.Operator, c.ToString(), i));
                    break;
                case '−': // юнікодний мінус
                    tokens.Add(new Token(TokenType.Operator, "-", i));
                    break;
                case '×':
                case '·':
                    tokens.Add(new Token(TokenType.Operator, "*", i));
                    break;
                case '÷':
                case ':':
                    tokens.Add(new Token(TokenType.Operator, "/", i));
                    break;
                case '(':
                case '[':
                    tokens.Add(new Token(TokenType.LeftParen, "(", i));
                    break;
                case ')':
                case ']':
                    tokens.Add(new Token(TokenType.RightParen, ")", i));
                    break;
                default:
                    throw new ParseException($"Недопустимий символ «{c}»", i);
            }

            i++;
        }

        return tokens;
    }

    private static bool IsDecimalSeparator(char c) => c is '.' or ',';

    private static Token ReadNumber(string s, ref int i)
    {
        int start = i;

        while (i < s.Length && char.IsDigit(s[i]))
            i++;

        if (i < s.Length && IsDecimalSeparator(s[i]))
        {
            i++;
            if (i >= s.Length || !char.IsDigit(s[i]))
                throw new ParseException("Після десяткового роздільника очікується цифра", i);
            while (i < s.Length && char.IsDigit(s[i]))
                i++;
        }

        // Експоненційний запис: 1e5, 2.5E-3. Літера e без цифр після неї — це константа e.
        if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
        {
            int j = i + 1;
            if (j < s.Length && (s[j] == '+' || s[j] == '-'))
                j++;
            if (j < s.Length && char.IsDigit(s[j]))
            {
                i = j;
                while (i < s.Length && char.IsDigit(s[i]))
                    i++;
            }
        }

        if (i < s.Length && IsDecimalSeparator(s[i]))
            throw new ParseException("Некоректне число: зайвий десятковий роздільник", i);

        string text = s.Substring(start, i - start);
        string normalized = text.Replace(',', '.');

        if (!double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            || double.IsInfinity(value))
        {
            throw new ParseException($"Некоректне число «{text}»", start);
        }

        return new Token(TokenType.Number, text, start, value);
    }

    private static Token ReadIdentifier(string s, ref int i)
    {
        int start = i;
        while (i < s.Length && char.IsLetterOrDigit(s[i]))
            i++;

        string name = s.Substring(start, i - start);
        string lower = name.ToLowerInvariant();

        if (lower == "x")
            return new Token(TokenType.Variable, "x", start);

        if (MathFunctions.TryGetConstant(lower, out double constant))
            return new Token(TokenType.Constant, lower, start, constant);

        if (MathFunctions.TryGetFunction(lower, out _))
            return new Token(TokenType.Function, lower, start);

        string hint = lower.Length > 1 && (lower.StartsWith('x') || lower.EndsWith('x'))
            ? " (можливо, пропущено знак «*»?)"
            : string.Empty;

        throw new ParseException($"Невідомий ідентифікатор «{name}»{hint}", start);
    }
}
