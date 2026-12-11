namespace FunctionPlotter.Core.Parsing;

/// <summary>Тип лексеми математичного виразу.</summary>
public enum TokenType
{
    Number,
    Variable,
    Constant,
    Function,
    Operator,
    LeftParen,
    RightParen
}

/// <summary>
/// Лексема (токен) — мінімальна смислова одиниця виразу:
/// число, змінна, константа, функція, оператор або дужка.
/// </summary>
/// <param name="Type">Тип лексеми.</param>
/// <param name="Text">Текстове подання (для операторів: + - * / ^ або neg для унарного мінуса).</param>
/// <param name="Position">Позиція першого символу лексеми у вихідному рядку (з 0).</param>
/// <param name="Value">Числове значення для чисел і констант.</param>
public sealed record Token(TokenType Type, string Text, int Position, double Value = 0)
{
    public override string ToString() => Text;
}
