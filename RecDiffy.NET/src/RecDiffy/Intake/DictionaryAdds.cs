using System.Collections.Immutable;

namespace RecDiffy;

internal static class DictionaryAdds
{
    public static IReadOnlyDictionary<(string Scheme, string Value), string> Append(
        this IReadOnlyDictionary<(string Scheme, string Value), string> source,
        (string Scheme, string Value) key,
        string value) =>
        new Dictionary<(string Scheme, string Value), string>(source) { [key] = value };

    public static IReadOnlySet<(string Scheme, string Value)> Append(
        this IReadOnlySet<(string Scheme, string Value)> source,
        (string Scheme, string Value) key) =>
        new HashSet<(string Scheme, string Value)>(source) { key };
}
