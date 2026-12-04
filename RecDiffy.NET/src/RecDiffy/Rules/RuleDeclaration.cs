using System.Collections.Immutable;

namespace RecDiffy;

/// <summary>How a rule call can write one argument: as text or a number, as a list, or as an object.</summary>
internal enum ArgumentKind
{
    Scalar,
    List,
    Map,
}

/// <summary>What the value of a rule argument names.</summary>
internal enum ReadTarget
{
    /// <summary>A source column of the side's file.</summary>
    Column,

    /// <summary>A declared field.</summary>
    Field,

    /// <summary>The source column of that name when the side lists one, and otherwise the declared field of that name.</summary>
    ColumnElseField,
}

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

/// <summary>
/// What a registered rule states about itself, so that a format version 2 profile can be checked against it: the arguments
/// it reads, each with the JSON kind it reads, and whether it rewrites the value its target field already holds. A rule that
/// states nothing has no declaration, and its arguments and target are not checked.
/// </summary>
/// <param name="Arguments">Every argument name the rule reads, beside <c>rule</c> and <c>when</c>, with its kind.</param>
/// <param name="RewritesInput">True when the rule reads the target it writes and writes it back changed, as <c>cash.toPerspective</c> does. False when a field the rule reads is never meant to be its own target.</param>
internal sealed record RuleDeclaration(IReadOnlyDictionary<string, ArgumentKind> Arguments, bool RewritesInput)
{
    /// <summary>The arguments that name what the rule reads, in the order the rule states them. The fields a rule reads whatever its arguments say are its <c>Reads</c>.</summary>
    public ImmutableArray<SourceArgument> Sources { get; init; } = [];

    /// <summary>The fields the rule reads as text by a name that is fixed in the rule, whatever its arguments say. In format version 2 such a field may not be declared Decimal or Date, whose display text is not stable.</summary>
    public ImmutableArray<string> TextFields { get; init; } = [];

    /// <summary>The field types the rule can write. One type for most rules. Empty when the rule writes nothing, or states nothing about what it writes.</summary>
    public ImmutableArray<FieldType> Writes { get; init; } = [];

    /// <summary>Where the number the rule writes comes from. Null when the rule writes no number.</summary>
    public NumberOrigin? Number { get; init; }

    public static RuleDeclaration Of(string[] scalars, string[] lists, string[] maps, bool rewritesInput = false) =>
        new(
            ImmutableDictionary<string, ArgumentKind>.Empty.WithComparers(StringComparer.Ordinal)
                .AddRange(scalars.Select(name => KeyValuePair.Create(name, ArgumentKind.Scalar)))
                .AddRange(lists.Select(name => KeyValuePair.Create(name, ArgumentKind.List)))
                .AddRange(maps.Select(name => KeyValuePair.Create(name, ArgumentKind.Map))),
            rewritesInput);

    public static RuleDeclaration Scalars(params string[] names) => Of(names, [], []);

    public RuleDeclaration Rewriting => this with { RewritesInput = true };

    public RuleDeclaration Column(params string[] names) => Reading(ReadTarget.Column, names);

    public RuleDeclaration Field(params string[] names) => Reading(ReadTarget.Field, names);

    public RuleDeclaration ColumnElseField(params string[] names) => Reading(ReadTarget.ColumnElseField, names);

    public RuleDeclaration Reading(SourceArgument argument) =>
        Arguments.ContainsKey(argument.Name)
            ? this with { Sources = Sources.Add(argument) }
            : throw new ArgumentException($"'{argument.Name}' is not an argument the rule declares, so it cannot name what the rule reads.", nameof(argument));

    public RuleDeclaration AsText(params string[] names) =>
        names.FirstOrDefault(name => Sources.Any(source => string.Equals(source.Name, name, StringComparison.Ordinal)) is false) is { } unread
            ? throw new ArgumentException($"'{unread}' is not an argument the rule reads, so it cannot be marked as read as text.", nameof(names))
            : this with { Sources = [.. Sources.Select(source => names.Contains(source.Name, StringComparer.Ordinal) ? source with { ReadAsText = true } : source)] };

    public RuleDeclaration ReadingTextFields(params string[] names) => this with { TextFields = [.. TextFields, .. names] };

    public RuleDeclaration Writing(params FieldType[] types) => this with { Writes = [.. types] };

    public RuleDeclaration WritingNumber(NumberOrigin origin) => this with { Writes = [FieldType.Decimal], Number = origin };

    private RuleDeclaration Reading(ReadTarget target, string[] names) =>
        names.Aggregate(this, (declaration, name) => declaration.Reading(new SourceArgument(name, target)));
}

internal static class CoreRuleDeclarations
{
    // The arguments each core rule reads, as its registration in RuleRegistry.CreateCore and its class read them.
    // Every core rule reads its from out of the row's source cells and nowhere else, so from names a source column.
    public static RuleRegistry DeclareCoreRules(this RuleRegistry registry) => registry
        .Declare("decimal.parse", RuleDeclaration.Scalars("from", "to").Column("from").WritingNumber(NumberOrigin.Source))
        .Declare("decimal.scale", RuleDeclaration.Scalars("from", "to", "factor").Column("from").WritingNumber(NumberOrigin.Source))
        .Declare("date.parse", RuleDeclaration.Of(["from", "to", "formatBy"], ["formats"], []).Column("from").Field("formatBy").AsText("formatBy").Writing(FieldType.Date))
        .Declare("symbol.map", RuleDeclaration.Of(["from", "to", "passthrough"], [], ["map"]).Column("from").Writing(FieldType.Symbol))
        .Declare("identifier.map", RuleDeclaration.Scalars("from", "to", "scheme", "scope").Column("from").Writing(FieldType.Identifier))
        .Declare("text.copy", RuleDeclaration.Scalars("from", "to").Column("from").Writing(FieldType.Text))
        .Declare("text.regex", RuleDeclaration.Scalars("from", "to", "pattern", "replacement", "ignoreCase", "passthrough", "case").Column("from").Writing(FieldType.Symbol, FieldType.Text))
        .Declare("required.present", RuleDeclaration.Of([], ["fields"], []).Field("fields"));
}
