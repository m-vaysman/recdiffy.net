using System.Data;
using System.Globalization;
using System.Reflection;
using RecDiffy.Results;

namespace RecDiffy.Extensions;

internal static class ResultGroups
{
    public static ResultGroup<TLeft, TRight>[] Of<TLeft, TRight>(RecResult<TLeft, TRight> result)
    {
        var matched = result.Matched
            .Select(match => (Status: match.Outcome.ToString(), match.Left, match.Right, Diffs: Describe(result.Result, match.Diffs)));
        var ambiguous = result.Ambiguous
            .Select(group => (Status: Statuses.Ambiguous, group.Left, group.Right, Diffs: ""));
        var leftOnly = result.LeftOnly
            .Select(left => (Status: Statuses.LeftOnly, Left: (IReadOnlyList<TLeft>)[left], Right: (IReadOnlyList<TRight>)[], Diffs: ""));
        var rightOnly = result.RightOnly
            .Select(right => (Status: Statuses.RightOnly, Left: (IReadOnlyList<TLeft>)[], Right: (IReadOnlyList<TRight>)[right], Diffs: ""));

        return
        [
            .. matched
                .Concat(ambiguous)
                .Concat(leftOnly)
                .Concat(rightOnly)
                .Select((group, index) => new ResultGroup<TLeft, TRight>(index + 1, group.Status, group.Left, group.Right, group.Diffs)),
        ];
    }

    private static string Describe(IReconciliationResult result, IEnumerable<FieldDiff> diffs) =>
        string.Join(" · ", diffs.Select(diff => $"{diff.Field.Name} {result.Format(diff.Left)} → {result.Format(diff.Right)}"));
}
