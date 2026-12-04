using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

public sealed record WhenClause(string Field, string? EqualsValue, string? NotEquals, IReadOnlyList<string>? In)
{
    /// <summary>Format version 2 only: which operands the profile wrote as JSON numbers, and their values. A number operand's text in <see cref="EqualsValue"/>, <see cref="NotEquals"/> or <see cref="In"/> is its invariant decimal text, so 100 and 100.00 are one operand. Null when every operand is text, and always null in any other format version.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WhenNumbers? Numbers { get; init; }

    // Different fields are never exclusive, and an in list is never exclusive.
    // Equals and not-equals exclude each other only when they name the same text.
    public static bool MutuallyExclusive(WhenClause? left, WhenClause? right) => (left, right) switch
    {
        (null, _) or (_, null) => false,
        var (first, second) when first.Field != second.Field => false,
        ({ EqualsValue: { } leftEquals }, { EqualsValue: { } rightEquals }) => leftEquals != rightEquals,
        ({ EqualsValue: { } leftEquals }, { NotEquals: { } rightNot }) => leftEquals == rightNot,
        ({ NotEquals: { } leftNot }, { EqualsValue: { } rightEquals }) => leftNot == rightEquals,
        _ => false,
    };
}

/// <summary>The operands of a <see cref="WhenClause"/> that the profile wrote as JSON numbers, as the decimals they are. A null entry is an operand that is text, or that the clause does not have. <see cref="In"/> is in the order of the clause's in list.</summary>
public sealed record WhenNumbers(decimal? EqualsValue, decimal? NotEquals, IReadOnlyList<decimal?>? In);

public sealed record FieldDeclaration(string Name, FieldType Type, FieldRole Role, int Scale);

public sealed record RuleCall(
    string Rule,
    WhenClause? When,
    IReadOnlyDictionary<string, string> Strings,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Lists,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Maps);

public sealed record NormalizationSide(
    IReadOnlyList<RuleCall> Identify,
    IReadOnlyList<RuleCall> Parse,
    IReadOnlyList<RuleCall> Derive,
    IReadOnlyList<RuleCall> Validate);

public sealed record RouteDeclaration(string Rule, string? Field, string? EqualsValue)
{
    /// <summary>Format version 2 only: the value of <see cref="EqualsValue"/> when the profile wrote it as a JSON number, so that 100 and 100.00 are one operand. Null when it is text, and always null in any other format version.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? EqualsNumber { get; init; }
}

public sealed record PassDeclaration(
    string Id,
    string Pass,
    IReadOnlyList<string> Key,
    IReadOnlyList<string> Block,
    IReadOnlyList<string> Conserve,
    string? Many,
    int? MaxGroupSize)
{
    /// <summary>Format version 2 only: the absolute tolerance, per conserved field, within which a group's sum still conserves. Null when the profile declares none. A field that is absent, or 0, conserves exactly.</summary>
    public IReadOnlyDictionary<string, decimal>? ConserveTolerance { get; init; }
}

public sealed record ToleranceDeclaration(string Kind, decimal? Absolute, decimal? Relative, string? Attributed, WhenClause? When, int? Days = null);

public sealed record FieldDiffDeclaration(ToleranceDeclaration Tolerance, string? Attributed, WhenClause? ApplicableWhen)
{
    /// <summary>Format version 2 only: how the field's value is obtained on an entry that combines several rows on a side, <c>sum</c> or <c>same</c>. Null when the profile declares nothing.</summary>
    public string? Combine { get; init; }
}

public sealed record DiffDeclaration(IReadOnlyDictionary<string, FieldDiffDeclaration> Fields);

public sealed record PathDeclaration(string Id, RouteDeclaration Route, IReadOnlyList<PassDeclaration> Passes, DiffDeclaration? Diff);

public sealed record SearchLimits(int MaxGroupSize, int MaxBlockItems, int MaxTargetsPerComponent, int MaxNodesPerTarget)
{
    public static SearchLimits Default { get; } = new(8, 24, 8, 250_000);
}

internal sealed record ConsolidationSide(LifecyclePlan? Lifecycle, IReadOnlyList<PackagePlan> Packages);

/// <summary>One side's declared reading: its culture name (empty for invariant) and whether its date formats are strict. Null means not declared.</summary>
public sealed record SourceReading(string? Culture, bool? StrictDateFormats);

public sealed record ProfileDocument
{
    public required int FormatVersion { get; init; }

    public required string ProfileId { get; init; }

    public required string Version { get; init; }

    public required MidpointMode Midpoint { get; init; }

    public required IReadOnlyList<FieldDeclaration> Fields { get; init; }

    public required IReadOnlyDictionary<string, NormalizationSide> Normalization { get; init; }

    public required IReadOnlyList<PathDeclaration> Paths { get; init; }

    public required IReadOnlyDictionary<string, string> SourceKeys { get; init; }

    public required SearchLimits Limits { get; init; }

    /// <summary>The culture both sides' text is read with, unless a side declares its own. Null means the server's culture, read once at compile. Empty means invariant.</summary>
    public string? Culture { get; init; }

    /// <summary>Whether <c>/</c> and <c>:</c> in date formats mean exactly those characters. Null means strict.</summary>
    public bool? StrictDateFormats { get; init; }

    /// <summary>Each side's own reading, keyed by side name. A side's declaration overrides the run's.</summary>
    public ImmutableDictionary<string, SourceReading> SourceReadings { get; init; } =
        ImmutableDictionary<string, SourceReading>.Empty.WithComparers(StringComparer.Ordinal);

    /// <summary>The source columns each side declares it reads, keyed by side name. A side with no entry declares none, and its names are not checked. A present entry, even an empty list, switches the check on.</summary>
    internal ImmutableDictionary<string, IReadOnlyList<string>> SourceColumns { get; init; } =
        ImmutableDictionary<string, IReadOnlyList<string>>.Empty.WithComparers(StringComparer.Ordinal);

    internal IReadOnlyDictionary<string, ConsolidationSide> Consolidation { get; init; } =
        new Dictionary<string, ConsolidationSide>(StringComparer.Ordinal);

    /// <summary>What the reader accepted but did not use, in the order of the profile text: a misspelt or repeated member, a value of a type it cannot use, enum text that is not an exact name. Empty when the reader ignored nothing, and empty for a document that was not parsed from text. It never enters the profile hash.</summary>
    public IReadOnlyList<ProfileDiagnostic> Diagnostics { get; init; } = ProfileDiagnostics.None;

    /// <summary>The fields whose text had no <c>scale</c> member, read as scale 0. Empty for a document that was not parsed from text. Format version 2 refuses such a field when it is compared. It never enters the profile hash.</summary>
    internal IReadOnlySet<string> FieldsWithoutScale { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    public static ProfileDocument Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return ProfileParser.Parse(json);
    }
}
