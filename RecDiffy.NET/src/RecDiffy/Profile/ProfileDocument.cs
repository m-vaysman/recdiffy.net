using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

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
