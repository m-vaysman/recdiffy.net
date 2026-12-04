using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

// What the comparison of one field reads beside the field itself. A condition is held against the left row and the right row,
// so a column it names is listed on both sides. Inputs is null when the field has no attribution or the attribution declares nothing.
internal sealed record ComparedReads(ResolvedRead? ApplicableWhen, ResolvedRead? ToleranceWhen, ImmutableArray<AttributionRead>? Inputs)
{
    public TypedWhen? ApplicableTyped { get; init; }

    public TypedWhen? ToleranceTyped { get; init; }
}
