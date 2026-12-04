using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;

namespace RecDiffy.Fix;

/// <summary>Which messages to keep, by tag value. A message is kept when every Include tag holds one of its values and no Exclude tag holds one of its values.</summary>
public sealed record FixFilter(
    IReadOnlyDictionary<int, IReadOnlyList<string>>? Include = null,
    IReadOnlyDictionary<int, IReadOnlyList<string>>? Exclude = null)
{
    public bool Keeps(FixMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return (Include ?? FrozenDictionary<int, IReadOnlyList<string>>.Empty).All(rule => message.Get(rule.Key) is { } value && rule.Value.Contains(value, StringComparer.Ordinal))
            && !(Exclude ?? FrozenDictionary<int, IReadOnlyList<string>>.Empty).Any(rule => message.Get(rule.Key) is { } value && rule.Value.Contains(value, StringComparer.Ordinal));
    }
}
