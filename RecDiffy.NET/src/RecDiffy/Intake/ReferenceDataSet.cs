using System.Collections.Immutable;

namespace RecDiffy;

public sealed record ReferenceDataSet(
    string Id,
    DateOnly AsOf,
    string ContentHash,
    IReadOnlyDictionary<string, string> LeiToCode,
    IReadOnlyDictionary<string, string> AliasToCode,
    IReadOnlyDictionary<string, string> DateFormatByCode)
{
    public static ReferenceDataSet Empty { get; } = new(
        "empty",
        default,
        "",
        ImmutableDictionary.Create<string, string>(StringComparer.Ordinal),
        ImmutableDictionary.Create<string, string>(StringComparer.Ordinal),
        ImmutableDictionary.Create<string, string>(StringComparer.Ordinal));

    public static ReferenceDataSet Create(
        string id,
        DateOnly asOf,
        string contentHash,
        IReadOnlyDictionary<string, string> leiToCode,
        IReadOnlyDictionary<string, string> aliasToCode,
        IReadOnlyDictionary<string, string> dateFormatByCode)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(contentHash);
        ArgumentNullException.ThrowIfNull(leiToCode);
        ArgumentNullException.ThrowIfNull(aliasToCode);
        ArgumentNullException.ThrowIfNull(dateFormatByCode);
        return new(id, asOf, contentHash, Freeze(leiToCode), Freeze(aliasToCode), Freeze(dateFormatByCode));
    }

    private static IReadOnlyDictionary<string, string> Freeze(IReadOnlyDictionary<string, string> source) =>
        source.ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
}
