using System.Diagnostics.CodeAnalysis;

namespace RecDiffy;

internal static class BlankText
{
    public static bool IsBlank([NotNullWhen(false)] this string? value) => string.IsNullOrWhiteSpace(value);

    public static bool HasText([NotNullWhen(true)] this string? value) => !string.IsNullOrWhiteSpace(value);
}
