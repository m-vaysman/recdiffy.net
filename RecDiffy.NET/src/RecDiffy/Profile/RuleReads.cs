using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

// What one compiled rule reads and writes. Reads is null for a rule that declares nothing about what it reads. Typed is the
// rule's condition as the run reads it, with its operands fixed: null when the rule has no condition.
internal sealed record RuleReads(RuleRead? Condition, ImmutableArray<RuleRead>? Reads, FieldType? WritesType, NumberOrigin? WritesNumber)
{
    public TypedWhen? Typed { get; init; }
}
