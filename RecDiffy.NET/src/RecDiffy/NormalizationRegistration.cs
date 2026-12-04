using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record NormalizationRegistration(
    string RuleId,
    RulePhase Phase,
    IReadOnlyList<string> Required,
    Func<RuleCall, FieldSchema, RuleSettings, INormalizationRule> CreateWithSettings)
{
    /// <summary>What the rule declares about its arguments and its target. Null when it declares nothing, which a format version 2 profile does not check.</summary>
    public RuleDeclaration? Declaration { get; init; }

    public INormalizationRule Create(RuleCall call, FieldSchema schema, MidpointMode midpoint) =>
        CreateWithSettings(call, schema, RuleSettings.Invariant(midpoint));
}
