using System.Collections.Immutable;

namespace RecDiffy;

/// <summary>A rule argument whose value names what the rule reads.</summary>
/// <param name="Name">The argument's name in the rule call. A list argument names one read for each item.</param>
/// <param name="Target">What the argument's value names.</param>
/// <param name="Default">The name the rule reads when the call leaves the argument out. Null when the rule then reads nothing for it.</param>
/// <param name="OnlyWith">The argument the call must also give for this one to be read. Null when it is read whenever it has a name.</param>
internal sealed record SourceArgument(string Name, ReadTarget Target, string? Default = null, string? OnlyWith = null)
{
    /// <summary>True when the rule reads the argument's value as text. In format version 2 such an argument may not name a Decimal or a Date field, whose display text is not stable.</summary>
    public bool ReadAsText { get; init; }
}
