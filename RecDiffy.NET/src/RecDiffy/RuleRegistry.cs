using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy;

public sealed record RuleRegistry
{
    internal ImmutableDictionary<string, NormalizationRegistration> Normalization { get; init; } =
        ImmutableDictionary.Create<string, NormalizationRegistration>(StringComparer.Ordinal);

    internal AttributionRegistry Attributions { get; init; } = AttributionRegistry.Empty;

    public static RuleRegistry CreateCore() =>
        new RuleRegistry()
            .RegisterWithSettings("decimal.parse", RulePhase.Parse, ["from", "to"], SourceDecimalRule.Parse)
            .RegisterWithSettings("decimal.scale", RulePhase.Parse, SourceDecimalRule.ScaleRequired, SourceDecimalRule.Scale)
            .RegisterWithSettings("date.parse", RulePhase.Parse, ["from", "to"], (call, _, settings) =>
                new PartyFormatDateRule(
                    call.Strings["from"],
                    call.Strings["to"],
                    call.Lists.TryGetValue("formats", out var formats) ? formats : [],
                    call.Strings.GetValueOrDefault("formatBy"),
                    settings.StrictDateFormats ? CultureDateParsing.Strict(settings.Culture) : settings.Culture))
            // Only the ordinal string "false" turns passthrough off. A missing parameter leaves it on.
            .Register("symbol.map", RulePhase.Identify, ["from", "to"], (call, _, _) =>
                new InvariantSymbolMapRule(
                    call.Strings["from"],
                    call.Strings["to"],
                    call.Maps.TryGetValue("map", out var map) ? map : ImmutableDictionary<string, string>.Empty,
                    call.Strings.GetValueOrDefault("passthrough") is not "false"))
            // A missing scope is an empty scope. The two share one intern bucket.
            .Register("identifier.map", RulePhase.Identify, ["from", "to", "scheme"], (call, _, _) =>
                new InvariantIdentifierMapRule(call.Strings["from"], call.Strings["to"], call.Strings["scheme"], call.Strings.GetValueOrDefault("scope") ?? ""))
            .Register("text.copy", RulePhase.Identify, ["from", "to"], (call, _, _) =>
                new InvariantTextCopyRule(call.Strings["from"], call.Strings["to"]))
            .Register("text.regex", RulePhase.Identify, RegexTextRule.Required, (call, schema, _) => RegexTextRule.Create(call, schema))
            .Register("required.present", RulePhase.Validate, ["fields"], (call, _, _) =>
                new RequiredPresentRule(call.Lists["fields"]))
            .DeclareCoreRules();

    internal RuleRegistry Register(
        string ruleId,
        RulePhase phase,
        IReadOnlyList<string> required,
        Func<RuleCall, FieldSchema, MidpointMode, INormalizationRule> create) =>
        RegisterWithSettings(ruleId, phase, required, (call, schema, settings) => create(call, schema, settings.Midpoint));

    internal RuleRegistry RegisterWithSettings(
        string ruleId,
        RulePhase phase,
        IReadOnlyList<string> required,
        Func<RuleCall, FieldSchema, RuleSettings, INormalizationRule> create) =>
        this with { Normalization = Normalization.Add(ruleId, new NormalizationRegistration(ruleId, phase, required, create)) };

    internal bool TryGet(string ruleId, [NotNullWhen(true)] out NormalizationRegistration? registration) =>
        Normalization.TryGetValue(ruleId, out registration);

    // Records what a registered rule reads and how it uses its target. A rule that is never declared stays unknown.
    internal RuleRegistry Declare(string ruleId, RuleDeclaration declaration) =>
        Normalization.TryGetValue(ruleId, out var registration)
            ? this with { Normalization = Normalization.SetItem(ruleId, registration with { Declaration = declaration }) }
            : throw new ArgumentException($"Rule '{ruleId}' is not registered, so it cannot be declared.", nameof(ruleId));
}
