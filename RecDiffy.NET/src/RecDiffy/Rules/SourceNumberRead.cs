using System.Globalization;

namespace RecDiffy.Rules;

// What one source cell states as a number. A refused read carries the diagnostic code that names why; the others carry none.
internal readonly record struct SourceNumberRead(SourceReadKind Kind, decimal Number, string Code)
{
    public static SourceNumberRead Of(decimal number) => new(SourceReadKind.Value, number, string.Empty);

    public static SourceNumberRead Blank { get; } = new(SourceReadKind.Blank, 0m, string.Empty);

    public static SourceNumberRead Refused(string code) => new(SourceReadKind.Refused, 0m, code);
}
