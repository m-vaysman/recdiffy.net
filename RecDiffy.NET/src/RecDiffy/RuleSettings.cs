using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy;

// What a side's rules are built with: the profile's midpoint, and the side's culture and date strictness, resolved once at compile.
// RefuseBeyondScale is set for a format version 2 profile: a rule that reads a source decimal then refuses one with digits past its scale.
internal sealed record RuleSettings(MidpointMode Midpoint, CultureInfo Culture, bool StrictDateFormats)
{
    public bool RefuseBeyondScale { get; init; }

    // Format version 2: the source columns the side lists, so a rule can decide once, when it is built, whether a name is a
    // column or a field. Null in format version 1, where a rule reads a name as it always has.
    public IReadOnlySet<string>? Columns { get; init; }

    // What one argument of a rule names on this side, as the compiled read contract records it. Null in format version 1, and
    // for a name that is neither.
    public ResolvedRead? Read(ReadTarget target, string name, FieldSchema schema) =>
        Columns is null ? null : ReadResolver.Argument(target, name, schema, Columns);

    public static RuleSettings Invariant(MidpointMode midpoint) => new(midpoint, CultureInfo.InvariantCulture, true);
}
