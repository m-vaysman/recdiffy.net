using System.Globalization;

namespace RecDiffy;

// Format version 2: the search for a group whose sums may differ from the target by a declared absolute tolerance, one per
// conserved field. SubsetSearch is not touched, and a pass that declares no tolerance never comes here.
//
// A group conserves when, for every conserved field, the distance between the sum of its rows and the target is at most that
// field's tolerance, both worked out with CheckedDecimal: a sum or distance past the decimal range is no group. The walk is
// SubsetSearch's walk over the same classes, in the same order, under the same size and node limits, and what it answers is
// answered as SubsetSearch answers it: a second group, or a group that takes part of a class, is a contest, and a budget that
// runs out is Incomplete, whatever else was found. The two changes are the ones a tolerance needs. A leaf is a group when
// every distance is within its tolerance. And a branch is cut only when no completion could land within the first field's
// tolerance: the running sum is past target + tolerance, or even every remaining row could not reach target - tolerance.
// Every other branch is walked, so a group inside the limits is found.
internal static class TolerantSubsetSearch
{
    public static TargetSearch Search(IReadOnlyList<ConservedClass> classes, decimal[] target, decimal[] tolerance, int maxGroup, int maxNodes, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(classes);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(tolerance);
        if (target is [])
            throw new ArgumentException("The target holds no conserved value.", nameof(target));
        if (tolerance.Length != target.Length)
            throw new ArgumentException(string.Create(CultureInfo.InvariantCulture, $"The target holds {target.Length} conserved values and {tolerance.Length} tolerances were given."), nameof(tolerance));
        if (tolerance.Any(value => value < 0m))
            throw new ArgumentException("A tolerance is negative.", nameof(tolerance));
        if (classes.Select(cls => Problem(cls, target.Length)).FirstOrDefault(problem => problem is not null) is { } problem)
            throw new ArgumentException(problem, nameof(classes));
        cancellation.ThrowIfCancellationRequested();
        if (classes is [])
            return new TargetSearch(SearchState.None, []);
        var counts = new int[classes.Count];
        var sums = new decimal[target.Length];
        var suffix = new decimal[classes.Count + 1];
        for (var index = classes.Count - 1; index >= 0; index--)
            suffix[index] = CheckedDecimal.Add(suffix[index + 1], CheckedDecimal.Multiply(classes[index].Values[0], classes[index].Items.Length)) ?? decimal.MaxValue;
        var nonNegative = classes.All(cls => cls.Values[0] >= 0m);
        // A bound past the decimal range is held at the range's end, which only cuts less.
        var high = CheckedDecimal.Add(target[0], tolerance[0]) ?? decimal.MaxValue;
        var low = CheckedDecimal.Subtract(target[0], tolerance[0]) ?? decimal.MinValue;
        var walk = new Walk(classes, target, tolerance, high, low, maxGroup, maxNodes, counts, sums, suffix, nonNegative, cancellation);
        walk.Go(0, 0);
        return walk.Finish();
    }

    private static string? Problem(ConservedClass? cls, int width) => cls switch
    {
        null => "A class is null.",
        { Values: null } => "A class has no conserved values.",
        { Items: null or [] } => "A class has no items.",
        { Values.Length: var length } when length != width => string.Create(CultureInfo.InvariantCulture, $"A class holds {length} conserved values and the target holds {width}."),
        _ => null,
    };

    private sealed class Walk(
        IReadOnlyList<ConservedClass> classes,
        decimal[] target,
        decimal[] tolerance,
        decimal high,
        decimal low,
        int maxGroup,
        int maxNodes,
        int[] counts,
        decimal[] sums,
        decimal[] suffix,
        bool nonNegative,
        CancellationToken cancellation)
    {
        private int _nodes;
        private bool _stop;
        private bool _incomplete;
        private bool _contest;
        private int[]? _solution;
        private readonly List<int> _drawn = [];

        public void Go(int index, int size)
        {
            cancellation.ThrowIfCancellationRequested();
            _nodes++;
            if (_nodes > maxNodes)
            {
                _incomplete = true;
                _stop = true;
                return;
            }

            if (index == classes.Count)
            {
                if (size >= 2 && size <= maxGroup && Conserved())
                    Record();
                return;
            }

            var cls = classes[index];
            var room = cls.Items.Length;
            var saved = sums.ToArray();
            for (var k = room; k >= 0 && !_stop; k--)
            {
                var next = size + k;
                if (next > maxGroup)
                    continue;
                if (Fits(cls, k) is false)
                    continue;
                Add(cls, k);
                if (nonNegative && sums[0] > high)
                {
                    Array.Copy(saved, sums, sums.Length);
                    continue;
                }

                if (nonNegative && CheckedDecimal.Add(sums[0], suffix[index + 1]) is { } reach && reach < low)
                {
                    Array.Copy(saved, sums, sums.Length);
                    break;
                }

                counts[index] = k;
                Go(index + 1, next);
                Array.Copy(saved, sums, sums.Length);
            }

            counts[index] = 0;
        }

        public TargetSearch Finish() => new(
            _incomplete ? SearchState.Incomplete : _contest ? SearchState.Contest : _solution is null ? SearchState.None : SearchState.Unique,
            [.. _drawn.Distinct()]);

        private bool Conserved()
        {
            for (var field = 0; field < target.Length; field++)
            {
                if (CheckedDecimal.Subtract(sums[field], target[field]) is not { } distance || (distance < 0m ? -distance : distance) > tolerance[field])
                    return false;
            }

            return true;
        }

        private void Record()
        {
            var whole = counts.Select((count, index) => count is 0 || count == classes[index].Items.Length).All(held => held);
            _drawn.AddRange(classes.SelectMany((cls, index) => counts[index] > 0 ? cls.Items : []));
            if (!whole || _solution is not null)
            {
                _contest = true;
                _stop = true;
                return;
            }

            _solution = [.. counts];
        }

        private bool Fits(ConservedClass cls, int count)
        {
            for (var field = 0; field < sums.Length; field++)
            {
                if (CheckedDecimal.Multiply(cls.Values[field], count) is not { } delta
                    || CheckedDecimal.Add(sums[field], delta) is not { } next
                    || CheckedDecimal.Subtract(next, delta) != sums[field]
                    || CheckedDecimal.Subtract(next, sums[field]) != delta)
                {
                    return false;
                }
            }

            return true;
        }

        private void Add(ConservedClass cls, int count)
        {
            for (var field = 0; field < sums.Length; field++)
                sums[field] += cls.Values[field] * count;
        }
    }
}
