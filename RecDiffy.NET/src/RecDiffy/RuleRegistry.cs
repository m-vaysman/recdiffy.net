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
            .RegisterWithSettings("decimal.parse", RulePhase.Parse, ["from", "to"], (call, schema, settings) =>
                settings.RefuseBeyondScale
                    ? new ExactScaleDecimalRule(call.Strings["from"], call.Strings["to"], schema.Scale(call.Strings["to"]), settings.Midpoint, settings.Culture.NumberFormat)
                    : new CultureDecimalRule(call.Strings["from"], call.Strings["to"], schema.Scale(call.Strings["to"]), settings.Midpoint, settings.Culture.NumberFormat))
            .RegisterWithSettings("decimal.scale", RulePhase.Parse, FactorDecimalRule.Required, FactorDecimalRule.Create)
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

internal sealed class FieldSchema(IReadOnlyList<FieldDeclaration> fields)
{
    private readonly ImmutableDictionary<string, FieldDeclaration> _fields = Index(fields);

    private static ImmutableDictionary<string, FieldDeclaration> Index(IReadOnlyList<FieldDeclaration> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return fields.ToImmutableDictionary(field => field.Name, StringComparer.Ordinal);
    }

    public bool TryGet(string name, [NotNullWhen(true)] out FieldDeclaration? field) => _fields.TryGetValue(name, out field);

    public int Scale(string name) => _fields[name].Scale;
}
