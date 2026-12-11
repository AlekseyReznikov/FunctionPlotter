namespace FunctionPlotter.Core.Parsing;

/// <summary>
/// Виняток синтаксичного аналізу. Містить позицію помилки у вихідному рядку,
/// щоб інтерфейс міг підказати користувачу, де саме помилка.
/// </summary>
public sealed class ParseException : Exception
{
    public ParseException(string message, int position)
        : base(message)
    {
        Position = position;
    }

    /// <summary>Позиція символу (з 0), на якому виявлено помилку.</summary>
    public int Position { get; }

    /// <summary>Повідомлення з номером позиції (нумерація з 1 — для користувача).</summary>
    public string UserMessage => $"Позиція {Position + 1}: {Message}";
}
