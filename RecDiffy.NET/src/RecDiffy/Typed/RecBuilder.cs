using System.Collections.Immutable;
using System.Globalization;
using System.Linq.Expressions;
using RecDiffy.Results;

namespace RecDiffy;

/// <summary>Reconciles two lists of your own objects, matching and comparing their properties, with no profile JSON to write.</summary>
public static class RecBuilder
{
    /// <summary>Starts a reconciliation of <paramref name="left"/> against <paramref name="right"/>. Both are read once, now.</summary>
    public static RecBuilder<TLeft, TRight> Between<TLeft, TRight>(IEnumerable<TLeft> left, IEnumerable<TRight> right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new RecBuilder<TLeft, TRight>([.. left], [.. right], "typed", "1.0.0", [], []);
    }
}
