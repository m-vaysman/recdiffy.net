using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace RecDiffy;

internal sealed record ProfileDraft(
    int FormatVersion,
    string ProfileId,
    string Version,
    MidpointMode Midpoint,
    ImmutableList<FieldDeclaration> Fields,
    ImmutableDictionary<string, string> SourceKeys,
    ImmutableDictionary<string, SideBuilder> Normalization,
    ImmutableDictionary<string, ConsolidationSide> Consolidation,
    ImmutableList<PathBuilder> Paths,
    SearchLimits Limits,
    string? Culture,
    bool? StrictDateFormats,
    ImmutableDictionary<string, SourceReading> SourceReadings,
    ImmutableDictionary<string, IReadOnlyList<string>> SourceColumns)
{
    public static ProfileDraft Empty(string profileId, string version) => new(
        1,
        profileId,
        version,
        MidpointMode.ToEven,
        [],
        ImmutableDictionary.Create<string, string>(StringComparer.Ordinal),
        ImmutableDictionary.Create<string, SideBuilder>(StringComparer.Ordinal),
        ImmutableDictionary.Create<string, ConsolidationSide>(StringComparer.Ordinal),
        [],
        SearchLimits.Default,
        null,
        null,
        ImmutableDictionary.Create<string, SourceReading>(StringComparer.Ordinal),
        ImmutableDictionary.Create<string, IReadOnlyList<string>>(StringComparer.Ordinal));
}
