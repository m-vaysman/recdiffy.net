using System.Collections.Immutable;
using System.Globalization;
using System.Linq.Expressions;
using RecDiffy.Results;

namespace RecDiffy;

/// <summary>A typed reconciliation's result, mapped back to the objects you passed in. <see cref="Result"/> holds everything else.</summary>
public sealed class RecResult<TLeft, TRight>
{
    // Ordinal is the index into the list passed to Between. Matched pairs are ordered by the earliest left ordinal.
    internal RecResult(IReconciliationResult result, ProfileDocument profile, ImmutableArray<TLeft> left, ImmutableArray<TRight> right)
    {
        Result = result;
        Profile = profile;
        var matched = result.Entries
            .Where(entry => entry.Alignment is Alignment.Matched)
            .OrderBy(entry => entry.Left.Min(member => member.Ordinal))
            .Select(entry => new RecMatch<TLeft, TRight>([.. entry.Left.Select(member => left[member.Ordinal])], [.. entry.Right.Select(member => right[member.Ordinal])], entry.Outcome, entry.Diffs))
            .ToArray();
        Matched = matched;
        Breaks = [.. matched.Where(match => match.Outcome is FieldOutcome.Break)];
        Ambiguous = [.. result.Entries
            .Where(entry => entry.Alignment is Alignment.Ambiguous)
            .Select(entry => new RecGroup<TLeft, TRight>([.. entry.Left.Select(member => left[member.Ordinal])], [.. entry.Right.Select(member => right[member.Ordinal])]))];
        LeftOnly = [.. Only(result, "left", Disposition.LeftOnly).Select(ordinal => left[ordinal])];
        RightOnly = [.. Only(result, "right", Disposition.RightOnly).Select(ordinal => right[ordinal])];
    }

    /// <summary>The engine's full result: every entry, row disposition, diagnostic and explanation.</summary>
    public IReconciliationResult Result { get; }

    /// <summary>The profile that ran, for <see cref="ProfileWriter.ToJson"/>.</summary>
    public ProfileDocument Profile { get; }

    /// <summary>Every matched pair, exact, within tolerance or with a break, in the order of the left items.</summary>
    public IReadOnlyList<RecMatch<TLeft, TRight>> Matched { get; }

    /// <summary>The matched pairs whose compared fields break.</summary>
    public IReadOnlyList<RecMatch<TLeft, TRight>> Breaks { get; }

    /// <summary>Items that could match more than one item on the other side, so none was chosen.</summary>
    public IReadOnlyList<RecGroup<TLeft, TRight>> Ambiguous { get; }

    public IReadOnlyList<TLeft> LeftOnly { get; }

    public IReadOnlyList<TRight> RightOnly { get; }

    private static IEnumerable<int> Only(IReconciliationResult result, string side, Disposition disposition) =>
        result.Rows.Where(row => row.Row.Source == side && row.Disposition == disposition).Select(row => row.Row.Ordinal).Order();
}
