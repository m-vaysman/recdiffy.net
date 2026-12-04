using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

public sealed record NormalizationSide(
    IReadOnlyList<RuleCall> Identify,
    IReadOnlyList<RuleCall> Parse,
    IReadOnlyList<RuleCall> Derive,
    IReadOnlyList<RuleCall> Validate);
