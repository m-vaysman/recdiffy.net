using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCVerdictHarness;

namespace RecDiffy.Tests;

// C7 oracle. A brute-force reference for the tolerant group search, and fixed-seed sweeps that hold the engine to it.
//
// The reference is the definition, nothing cleverer: it tries every subset of the many-side rows of two to maxGroup rows, and a
// subset is a group when, in every conserved field, its sum is within that field's tolerance of the target. No group is
// None. Exactly one group is Unique. Two or more is a Contest: the engine's policy for exact sums, where a second group, or
// part of a class of equal rows, makes the target ambiguous, whether or not one of the groups is exact. The sweeps compare the
// search itself, the search under a budget that runs out, and a whole reconciliation, which also checks how the entry reads.
public class SemanticsGroupC7OracleTests
{
    private const int Unbounded = 5_000_000;

    private static readonly decimal[] Tolerances = [0m, 0.01m, 0.02m, 0.10m, 1.00m];

    private static decimal Cents(int cents) => new(Math.Abs(cents), 0, 0, cents < 0, 2);

    private static string Key(decimal[] values) => string.Join("|", values.Select(value => value.ToString(CultureInfo.InvariantCulture)));

    private static ConservedClass[] ClassesOf(IReadOnlyList<decimal[]> rows) =>
        [.. rows.Select((values, index) => (Values: values, Index: index))
            .GroupBy(pair => Key(pair.Values), StringComparer.Ordinal)
            .Select(group => new ConservedClass(group.First().Values, [.. group.Select(pair => pair.Index)]))
            .OrderByDescending(cls => cls.Values[0])
            .ThenBy(cls => Key(cls.Values), StringComparer.Ordinal)];

    // Every subset of two to maxGroup rows whose sums are within the tolerance of the target in every field.
    private static List<int[]> Groups(IReadOnlyList<decimal[]> rows, decimal[] target, decimal[] tolerance, int maxGroup)
    {
        var found = new List<int[]>();
        for (var mask = 1; mask < 1 << rows.Count; mask++)
        {
            int[] members = [.. Enumerable.Range(0, rows.Count).Where(index => (mask >> index & 1) == 1)];
            if (members.Length < 2 || members.Length > maxGroup)
                continue;
            var within = Enumerable.Range(0, target.Length).All(field => Math.Abs(members.Sum(index => rows[index][field]) - target[field]) <= tolerance[field]);
            if (within)
                found.Add(members);
        }

        return found;
    }

    private static SearchState Expected(List<int[]> groups) => groups.Count switch
    {
        0 => SearchState.None,
        1 => SearchState.Unique,
        _ => SearchState.Contest,
    };

    private sealed record Case(decimal[][] Rows, decimal[] Target, decimal[] Tolerance, int MaxGroup);

    // Up to 11 rows from a small pool of values, so classes of equal rows are common. Some cases hold negatives and zeros.
    // The target is the sum of some rows, nudged by a few cents, or an arbitrary value.
    private static Case Generate(int seed, int fields, int maxRows = 12)
    {
        var random = new Random(seed);
        var negatives = random.Next(5) is 0;
        var pool = Enumerable.Range(0, random.Next(3, 9)).Select(_ => random.Next(negatives ? -300 : 0, 1_500)).ToArray();
        var count = random.Next(2, maxRows);
        var rows = Enumerable.Range(0, count)
            .Select(_ => Enumerable.Range(0, fields).Select(field => Cents(random.Next(3) is 0 ? random.Next(negatives ? -300 : 0, 1_500) : pool[(random.Next(pool.Length) + field) % pool.Length])).ToArray())
            .ToArray();
        var chosen = Enumerable.Range(0, count).Where(_ => random.Next(3) is 0).ToArray();
        var nudge = random.Next(-3, 4);
        var target = Enumerable.Range(0, fields)
            .Select(field => random.Next(4) is 0
                ? Cents(random.Next(0, 3_000))
                : Cents((int)chosen.Sum(index => rows[index][field] * 100m) + (field is 0 ? nudge : random.Next(-1, 2))))
            .ToArray();
        var tolerance = Enumerable.Range(0, fields).Select(_ => Tolerances[random.Next(Tolerances.Length)]).ToArray();
        return new Case(rows, target, tolerance, new[] { 2, 3, 4, 8 }[random.Next(4)]);
    }

    private static string Describe(Case test) =>
        $"rows [{string.Join("; ", test.Rows.Select(Key))}] target [{Key(test.Target)}] tolerance [{Key(test.Tolerance)}] maxGroup {test.MaxGroup.ToString(CultureInfo.InvariantCulture)}";

    // The search agrees with the reference: the same state, and for a unique group exactly its rows.
    [Fact]
    public void The_tolerant_search_agrees_with_a_brute_force_reference_on_thousands_of_small_blocks()
    {
        var failures = new List<string>();
        var states = new Dictionary<SearchState, int>();
        for (var seed = 0; seed < 6_000; seed++)
        {
            var test = Generate(7_000 + seed, 1 + seed % 2);
            var groups = Groups(test.Rows, test.Target, test.Tolerance, test.MaxGroup);
            var result = TolerantSubsetSearch.Search(ClassesOf(test.Rows), test.Target, test.Tolerance, test.MaxGroup, Unbounded);
            states[result.State] = states.GetValueOrDefault(result.State) + 1;
            var union = groups.SelectMany(group => group).ToHashSet();
            var agrees = result.State == Expected(groups) && result.State switch
            {
                SearchState.Unique => result.DrawnItems.Order().SequenceEqual(groups[0]),
                SearchState.Contest => result.DrawnItems.Length > 0 && result.DrawnItems.All(union.Contains),
                _ => result.DrawnItems.Length is 0,
            };
            if (!agrees)
                failures.Add($"seed {seed.ToString(CultureInfo.InvariantCulture)}: engine {result.State} drawn [{string.Join(",", result.DrawnItems)}], reference {groups.Count.ToString(CultureInfo.InvariantCulture)} groups; {Describe(test)}");
        }

        Assert.Empty(failures.Take(10));
        Assert.True(states[SearchState.None] > 500 && states[SearchState.Unique] > 500 && states[SearchState.Contest] > 500, string.Join(", ", states));
    }

    // With every tolerance 0 the tolerant search is SubsetSearch: the same state and rows, whatever the budget.
    [Fact]
    public void With_no_tolerance_the_tolerant_search_and_the_exact_search_answer_alike_under_any_budget()
    {
        var failures = new List<string>();
        for (var seed = 0; seed < 3_000; seed++)
        {
            var test = Generate(31_000 + seed, 1 + seed % 2);
            var zero = test.Tolerance.Select(_ => 0m).ToArray();
            foreach (var budget in new[] { 1, 2, 3, 5, 9, 20, 60, Unbounded })
            {
                var tolerant = TolerantSubsetSearch.Search(ClassesOf(test.Rows), test.Target, zero, test.MaxGroup, budget);
                var exact = SubsetSearch.Search(ClassesOf(test.Rows), test.Target, test.MaxGroup, budget);
                if (tolerant.State != exact.State || !tolerant.DrawnItems.SequenceEqual(exact.DrawnItems))
                    failures.Add($"seed {seed.ToString(CultureInfo.InvariantCulture)} budget {budget.ToString(CultureInfo.InvariantCulture)}: tolerant {tolerant.State}, exact {exact.State}; {Describe(test)}");
            }
        }

        Assert.Empty(failures.Take(10));
    }

    // A budget that runs out is Incomplete. A budget that does not is the answer the unbounded search gives. Nothing else: a
    // group is never missed silently.
    [Fact]
    public void A_search_that_runs_out_of_budget_is_incomplete_and_one_that_does_not_is_the_full_answer()
    {
        var failures = new List<string>();
        var incomplete = 0;
        for (var seed = 0; seed < 3_000; seed++)
        {
            var test = Generate(59_000 + seed, 1 + seed % 2);
            var full = TolerantSubsetSearch.Search(ClassesOf(test.Rows), test.Target, test.Tolerance, test.MaxGroup, Unbounded);
            foreach (var budget in new[] { 1, 2, 3, 4, 6, 10, 25, 100, 400 })
            {
                var bounded = TolerantSubsetSearch.Search(ClassesOf(test.Rows), test.Target, test.Tolerance, test.MaxGroup, budget);
                incomplete += bounded.State is SearchState.Incomplete ? 1 : 0;
                if (bounded.State is not SearchState.Incomplete && (bounded.State != full.State || !bounded.DrawnItems.SequenceEqual(full.DrawnItems)))
                    failures.Add($"seed {seed.ToString(CultureInfo.InvariantCulture)} budget {budget.ToString(CultureInfo.InvariantCulture)}: {bounded.State} but the full search is {full.State}; {Describe(test)}");
            }
        }

        Assert.Empty(failures.Take(10));
        Assert.True(incomplete > 1_000, incomplete.ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    public void A_sum_or_a_distance_past_the_decimal_range_is_no_group_and_not_a_crash()
    {
        var sums = ClassesOf([[decimal.MaxValue], [decimal.MaxValue], [1m]]);
        var distances = ClassesOf([[decimal.MaxValue], [0m], [-1m]]);

        var overflowingSums = TolerantSubsetSearch.Search(sums, [decimal.MaxValue], [decimal.MaxValue], 8, Unbounded);
        var overflowingDistance = TolerantSubsetSearch.Search(distances, [decimal.MinValue], [decimal.MaxValue], 8, Unbounded);

        Assert.Equal(SearchState.None, overflowingSums.State);
        Assert.Equal(SearchState.Unique, overflowingDistance.State);
        Assert.Equal([1, 2], overflowingDistance.DrawnItems.Order());
    }

    [Fact]
    public void The_tolerant_search_refuses_what_the_exact_search_refuses()
    {
        var classes = ClassesOf([[1m], [2m]]);

        Assert.Throws<ArgumentException>(() => TolerantSubsetSearch.Search(classes, [], [], 8, 10));
        Assert.Throws<ArgumentException>(() => TolerantSubsetSearch.Search(classes, [3m], [], 8, 10));
        Assert.Throws<ArgumentException>(() => TolerantSubsetSearch.Search(classes, [3m], [-0.01m], 8, 10));
        Assert.Throws<ArgumentException>(() => TolerantSubsetSearch.Search(classes, [3m, 1m], [0m, 0m], 8, 10));
        Assert.Equal(SearchState.None, TolerantSubsetSearch.Search([], [3m], [0.01m], 8, 10).State);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.Throws<OperationCanceledException>(() => TolerantSubsetSearch.Search(classes, [3m], [0m], 8, 10, cancelled.Token));
    }

    // A whole reconciliation: one target on the right against the rows on the left, in one block.
    private static string ProfileOf(int version, decimal tolerance) =>
        Document(
            version,
            [InstrumentField, Field("Quantity", "Decimal", "Economic", 2)],
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            "Id,Sym,Qty",
            "{ \"id\": \"all\", \"route\": { \"rule\": \"route.all\" },\n    \"passes\": [ { \"id\": \"G1\", \"pass\": \"match.groupSum\", \"block\": [ \"Instrument\" ], \"conserve\": [ \"Quantity\" ], \"many\": \"left\""
            + (version is 2 && tolerance > 0m ? ", \"conserveTolerance\": { \"Quantity\": \"" + tolerance.ToString(CultureInfo.InvariantCulture) + "\" }" : "")
            + " } ],\n    \"diff\": { \"fields\": { } } }");

    private static readonly Dictionary<(int, decimal), CompiledProfile> Compiled = new();

    private static CompiledProfile CompiledFor(int version, decimal tolerance)
    {
        lock (Compiled)
        {
            if (!Compiled.TryGetValue((version, tolerance), out var profile))
                Compiled[(version, tolerance)] = profile = Reconciler.Compile(ProfileDocument.Parse(ProfileOf(version, tolerance)), TradingRulePack.AddTo(RuleRegistry.CreateCore()));
            return profile;
        }
    }

    private static RecordSource Source(string name, string table)
    {
        var lines = table.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var columns = lines[0].Split(',');
        var rows = lines.Skip(1).Select(line => line.Split(',')).ToArray();
        var map = columns.Select((column, index) => (column, index))
            .Aggregate(new SourceMap<string[]>(), (acc, pair) => acc.Text(pair.column, row => pair.index < row.Length ? row[pair.index] : ""));
        return RecordSources.FromObjects(name, rows, map);
    }

    private static string Table(string prefix, IEnumerable<decimal> values) =>
        "Id,Sym,Qty\n" + string.Join("\n", values.Select((value, index) => $"{prefix}{(index + 1).ToString(CultureInfo.InvariantCulture)},ABC,{value.ToString(CultureInfo.InvariantCulture)}"));

    private static string Shape(IReconciliationResult result) =>
        string.Join(" | ", result.Entries
            .Select(entry => $"{entry.Alignment}:{string.Join("+", entry.Left.Concat(entry.Right).Select(row => row.RowKey).Order(StringComparer.Ordinal))}:{(entry.Alignment is Alignment.Matched ? entry.Outcome.ToString() : "")}")
            .Order(StringComparer.Ordinal));

    private static IReconciliationResult Reconcile(CompiledProfile profile, decimal[] left, decimal target, RunOptions? options = null) =>
        Reconciler.Run(profile, Source("left", Table("L", left)), Source("right", Table("R", [target])), ReferenceDataSet.Empty, options);

    [Fact]
    public void A_whole_reconciliation_agrees_with_the_reference_and_reads_the_tolerance_in_the_entry()
    {
        var failures = new List<string>();
        var shapes = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var seed = 0; seed < 900; seed++)
        {
            var test = Generate(83_000 + seed, 1, 9);
            var tolerance = new[] { 0m, 0.01m, 0.02m, 0.10m, 1.00m }[seed % 5];
            var rows = test.Rows.Select(row => row[0]).Take(8).ToArray();
            var target = test.Target[0];
            var groups = Groups(rows.Select(row => new[] { row }).ToArray(), [target], [tolerance], 8);
            var result = Reconcile(CompiledFor(2, tolerance), rows, target);
            var left = result.Entries.Where(entry => entry.Alignment is Alignment.LeftOnly).SelectMany(entry => entry.Left).Select(row => row.RowKey).ToHashSet(StringComparer.Ordinal);
            string[] keys = [.. Enumerable.Range(1, rows.Length).Select(index => "L" + index.ToString(CultureInfo.InvariantCulture))];
            var problem = (Expected(groups), result.Entries.Where(entry => entry.Alignment is Alignment.Matched).ToArray(), result.Entries.Count(entry => entry.Alignment is Alignment.Ambiguous)) switch
            {
                (SearchState.None, [], 0) when result.Entries.Count(entry => entry.Alignment is Alignment.RightOnly) is 1 && left.Count == rows.Length => null,
                (SearchState.Contest, [], 1) when result.Entries.All(entry => entry.Alignment is Alignment.Ambiguous or Alignment.LeftOnly) => null,
                (SearchState.Unique, [var matched], 0) => EntryProblem(matched, groups[0].Select(index => keys[index]).Order(StringComparer.Ordinal).ToArray(), rows, target, tolerance),
                var other => $"{other.Item1}, {other.Item2.Length.ToString(CultureInfo.InvariantCulture)} matched, {other.Item3.ToString(CultureInfo.InvariantCulture)} ambiguous",
            };
            shapes[Expected(groups).ToString()] = shapes.GetValueOrDefault(Expected(groups).ToString()) + 1;
            if (problem is not null)
                failures.Add($"seed {seed.ToString(CultureInfo.InvariantCulture)} tolerance {tolerance.ToString(CultureInfo.InvariantCulture)}: {problem}; left [{string.Join(", ", rows)}] right {target.ToString(CultureInfo.InvariantCulture)}");
        }

        Assert.Empty(failures.Take(10));
        Assert.True(shapes[nameof(SearchState.None)] > 100 && shapes[nameof(SearchState.Unique)] > 100 && shapes[nameof(SearchState.Contest)] > 50, string.Join(", ", shapes));
    }

    // The matched entry holds the group, and is Exact when the sum is the value and WithinTolerance, with the distance, when it is not.
    private static string? EntryProblem(ResultEntry matched, string[] expectedLeft, decimal[] rows, decimal target, decimal tolerance)
    {
        var left = matched.Left.Select(row => row.RowKey).Order(StringComparer.Ordinal).ToArray();
        var sum = expectedLeft.Sum(key => rows[int.Parse(key.AsSpan(1), CultureInfo.InvariantCulture) - 1]);
        var distance = target - sum;
        return (left.SequenceEqual(expectedLeft, StringComparer.Ordinal), distance, matched.Outcome, matched.Diffs) switch
        {
            (false, _, _, _) => $"matched [{string.Join(",", left)}], expected [{string.Join(",", expectedLeft)}]",
            (_, 0m, FieldOutcome.Exact, []) => null,
            (_, not 0m, FieldOutcome.WithinTolerance, [{ Outcome: FieldOutcome.WithinTolerance } diff])
                when diff.Delta.Number == distance && Math.Abs(distance) <= tolerance && diff.Tolerance.Value is "ConserveAbsolute" => null,
            _ => $"entry {matched.Outcome} with {matched.Diffs.Length.ToString(CultureInfo.InvariantCulture)} diffs for distance {distance.ToString(CultureInfo.InvariantCulture)}",
        };
    }

    // Tolerance 0 is the exact search: a version 2 profile that declares 0, one that declares nothing and a version 1 profile give
    // the same result on the same data.
    [Fact]
    public void With_a_tolerance_of_nothing_version_two_and_version_one_reconcile_alike()
    {
        var failures = new List<string>();
        for (var seed = 0; seed < 600; seed++)
        {
            var test = Generate(97_000 + seed, 1, 9);
            var rows = test.Rows.Select(row => row[0]).Take(8).ToArray();
            var shapes = new[] { CompiledFor(1, 0m), CompiledFor(2, 0m) }.Select(profile => Shape(Reconcile(profile, rows, test.Target[0]))).Distinct(StringComparer.Ordinal).ToArray();
            if (shapes.Length != 1)
                failures.Add($"seed {seed.ToString(CultureInfo.InvariantCulture)}: {string.Join(" || ", shapes)}");
        }

        Assert.Empty(failures.Take(10));
    }

    [Fact]
    public void A_whole_reconciliation_does_not_depend_on_row_order_or_parallelism()
    {
        var failures = new List<string>();
        for (var seed = 0; seed < 300; seed++)
        {
            var test = Generate(113_000 + seed, 1, 9);
            var rows = test.Rows.Select(row => row[0]).Take(8).ToArray();
            var shuffled = rows.OrderBy(row => (row * 7919m) % 13m).Reverse().ToArray();
            var profile = CompiledFor(2, 0.02m);
            var shapes = new[]
            {
                Shape(Reconcile(profile, rows, test.Target[0], new RunOptions(1))),
                Shape(Reconcile(profile, rows, test.Target[0], new RunOptions(4))),
            }.Distinct(StringComparer.Ordinal).ToArray();
            var reordered = Reconcile(profile, shuffled, test.Target[0]);
            var keysOf = Enumerable.Range(1, shuffled.Length).ToDictionary(index => "L" + index.ToString(CultureInfo.InvariantCulture), index => shuffled[index - 1], StringComparer.Ordinal);
            var original = Reconcile(profile, rows, test.Target[0]);
            var sameValues = ValuesOf(original, rows.Select((row, index) => ("L" + (index + 1).ToString(CultureInfo.InvariantCulture), row)).ToDictionary(pair => pair.Item1, pair => pair.row, StringComparer.Ordinal))
                == ValuesOf(reordered, keysOf);
            if (shapes.Length != 1 || !sameValues)
                failures.Add($"seed {seed.ToString(CultureInfo.InvariantCulture)}: {string.Join(" || ", shapes)}");
        }

        Assert.Empty(failures.Take(10));
    }

    // What each entry holds, as the values of its rows, so two runs that number the same rows differently can be compared.
    private static string ValuesOf(IReconciliationResult result, Dictionary<string, decimal> values) =>
        string.Join(" | ", result.Entries
            .Select(entry => entry.Alignment + ":" + string.Join(",", entry.Left.Select(row => values[row.RowKey]).Order().Select(value => value.ToString(CultureInfo.InvariantCulture))))
            .Order(StringComparer.Ordinal));
}
