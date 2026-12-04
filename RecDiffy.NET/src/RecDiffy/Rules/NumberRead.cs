using System.Globalization;

namespace RecDiffy.Rules;

internal readonly record struct NumberRead
{
    private readonly decimal _value;

    // Missing and Failed both store zero. Kind is the only signal that separates them.
    private NumberRead(NumberKind kind, decimal value)
    {
        Kind = kind;
        _value = value;
    }

    public NumberKind Kind { get; }

    public static NumberRead Missing { get; } = new(NumberKind.Missing, 0m);

    public static NumberRead Failed { get; } = new(NumberKind.Failed, 0m);

    public static NumberRead Of(decimal value) => new(NumberKind.Value, value);

    public T Convert<T>(Func<decimal, T> value, Func<T> missing, Func<T> failed)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(missing);
        ArgumentNullException.ThrowIfNull(failed);
        return Kind switch
        {
            NumberKind.Value => value(_value),
            NumberKind.Missing => missing(),
            _ => failed(),
        };
    }
}
