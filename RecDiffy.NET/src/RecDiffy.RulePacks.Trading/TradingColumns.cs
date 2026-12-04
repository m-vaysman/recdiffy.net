using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

/// <summary>Which trading rule parameters name source columns, for <see cref="ProfileCheck.AgainstHeaders"/>. Every rule's <c>from</c> is a column already.</summary>
public static class TradingColumns
{
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Parameters { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["side.resolve"] = ["code", "quantity", "perspective"],
        }.ToImmutableDictionary(StringComparer.Ordinal);
}
