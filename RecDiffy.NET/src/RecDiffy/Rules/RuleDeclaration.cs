using System.Collections.Immutable;

namespace RecDiffy;

/// <summary>How a rule call can write one argument: as text or a number, as a list, or as an object.</summary>
internal enum ArgumentKind
{
    Scalar,
    List,
    Map,
}

/// <summary>
/// What a registered rule states about itself, so that a format version 2 profile can be checked against it: the arguments
/// it reads, each with the JSON kind it reads, and whether it rewrites the value its target field already holds. A rule that
/// states nothing has no declaration, and its arguments and target are not checked.
/// </summary>
/// <param name="Arguments">Every argument name the rule reads, beside <c>rule</c> and <c>when</c>, with its kind.</param>
/// <param name="RewritesInput">True when the rule reads the target it writes and writes it back changed, as <c>cash.toPerspective</c> does. False when a field the rule reads is never meant to be its own target.</param>
internal sealed record RuleDeclaration(IReadOnlyDictionary<string, ArgumentKind> Arguments, bool RewritesInput)
{
    public static RuleDeclaration Of(string[] scalars, string[] lists, string[] maps, bool rewritesInput = false) =>
        new(
            ImmutableDictionary<string, ArgumentKind>.Empty.WithComparers(StringComparer.Ordinal)
                .AddRange(scalars.Select(name => KeyValuePair.Create(name, ArgumentKind.Scalar)))
                .AddRange(lists.Select(name => KeyValuePair.Create(name, ArgumentKind.List)))
                .AddRange(maps.Select(name => KeyValuePair.Create(name, ArgumentKind.Map))),
            rewritesInput);

    public static RuleDeclaration Scalars(params string[] names) => Of(names, [], []);

    public RuleDeclaration Rewriting => this with { RewritesInput = true };
}

internal static class CoreRuleDeclarations
{
    // The arguments each core rule reads, as its registration in RuleRegistry.CreateCore and its class read them.
    public static RuleRegistry DeclareCoreRules(this RuleRegistry registry) => registry
        .Declare("decimal.parse", RuleDeclaration.Scalars("from", "to"))
        .Declare("decimal.scale", RuleDeclaration.Scalars("from", "to", "factor"))
        .Declare("date.parse", RuleDeclaration.Of(["from", "to", "formatBy"], ["formats"], []))
        .Declare("symbol.map", RuleDeclaration.Of(["from", "to", "passthrough"], [], ["map"]))
        .Declare("identifier.map", RuleDeclaration.Scalars("from", "to", "scheme", "scope"))
        .Declare("text.copy", RuleDeclaration.Scalars("from", "to"))
        .Declare("text.regex", RuleDeclaration.Scalars("from", "to", "pattern", "replacement", "ignoreCase", "passthrough", "case"))
        .Declare("required.present", RuleDeclaration.Of([], ["fields"], []));
}
