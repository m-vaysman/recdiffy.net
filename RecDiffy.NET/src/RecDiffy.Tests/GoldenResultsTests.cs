using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// What the engine returns for two fixed pairs of inputs, as text, compared with Goldens/golden-trades.txt and
// Goldens/golden-structures.txt. Any change in a result fails here, on net8.0 and net10.0: entries, diffs, rows,
// diagnostics, the summary, explanations, the raw cells, canonical values and trace of every row, and two side-by-side
// views, all in the order the engine returns them (spec v3.1 §10.1).
//
// Accepting an intended change is a manual step: copy the .actual.txt file the failure names over the golden file and
// commit it. Nothing rewrites a golden file.
public class GoldenResultsTests
{
    private static readonly int[] Seeds = [1, 2, 3, 5, 8, 13, 21, 34];

    public static TheoryData<string> Scenarios => ["trades", "structures"];

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void The_result_matches_the_golden_file(string name)
    {
        var scenario = Scenario(name);

        var failure = GoldenText.Check(GoldenText.Lines(GoldenResult.Text(scenario, GoldenResult.Run(scenario))), GoldenPath(scenario), ActualPath(scenario, "run"));

        Assert.True(failure is null, failure);
    }

    // Spec v3.1 §10.1: the same rows in any order give the same result. A SourceRef carries the row's position in its
    // input, so each shuffled position is mapped back to the position the fixed input has. Three orders follow the
    // input, and only they are put in a fixed order before the two texts are compared: the rows; unmatched entries of
    // one alignment on one route, among themselves; and inside an entry, the members of an unmatched entry and the
    // copies of one row key. §10.1 allows that: commit order "affects output order only". Everything else must be in
    // the same order, the matched entries and their members included.
    [Theory]
    [MemberData(nameof(Scenarios))]
    public void The_result_is_the_same_for_rows_in_any_order(string name)
    {
        var scenario = Scenario(name);
        var expected = GoldenText.Lines(GoldenResult.Text(scenario, GoldenResult.Run(scenario), anyOrder: true));
        var shuffles = Seeds.Select(seed => (Name: $"seed {seed.ToInvariant()}", Left: Shuffled(scenario.Left.Count, seed), Right: Shuffled(scenario.Right.Count, seed + 1000)))
            .Append((Name: "reversed", Left: [.. Enumerable.Range(0, scenario.Left.Count).Reverse()], Right: [.. Enumerable.Range(0, scenario.Right.Count).Reverse()]));

        string[] failures =
        [
            .. shuffles
                .Select(shuffle => (shuffle.Name, Lines: GoldenText.Lines(GoldenResult.Text(scenario, GoldenResult.Run(scenario, shuffle.Left, shuffle.Right), anyOrder: true, shuffle.Left, shuffle.Right))))
                .Select(run => GoldenText.Difference(expected, run.Lines) is { } difference ? $"Rows shuffled with {run.Name} give a different result:\n{difference}" : null)
                .OfType<string>(),
        ];

        Assert.True(failures.Length is 0, string.Join("\n\n", failures));
    }

    // The profiles declare their cultures, so the machine's culture changes nothing (spec v3.1 §3.5).
    [Theory]
    [InlineData("trades", "")]
    [InlineData("trades", "de-DE")]
    [InlineData("trades", "tr-TR")]
    [InlineData("trades", "fr-FR")]
    [InlineData("trades", "ar-SA")]
    [InlineData("structures", "")]
    [InlineData("structures", "de-DE")]
    [InlineData("structures", "tr-TR")]
    [InlineData("structures", "fr-FR")]
    [InlineData("structures", "ar-SA")]
    public void The_result_is_the_same_under_any_machine_culture(string name, string machine)
    {
        var scenario = Scenario(name);
        var before = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(machine);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(machine);

            var failure = GoldenText.Check(GoldenText.Lines(GoldenResult.Text(scenario, GoldenResult.Run(scenario))), GoldenPath(scenario), ActualPath(scenario, "culture"));

            Assert.True(failure is null, failure);
        }
        finally
        {
            (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture) = before;
        }
    }

    // RunOptions: "The value does not change the result."
    [Theory]
    [MemberData(nameof(Scenarios))]
    public void The_result_is_the_same_when_result_building_runs_in_parallel(string name)
    {
        var scenario = Scenario(name);
        var result = GoldenResult.Run(scenario, options: new RunOptions(MaxDegreeOfParallelism: 4));

        var failure = GoldenText.Check(GoldenText.Lines(GoldenResult.Text(scenario, result)), GoldenPath(scenario), ActualPath(scenario, "parallel"));

        Assert.True(failure is null, failure);
    }

    [Fact]
    public async Task The_trades_result_is_the_same_from_RunAsync()
    {
        var scenario = GoldenTrades.Scenario;
        var result = await Reconciler.RunAsync(scenario.Compile(), GoldenTrades.LeftSource(), GoldenTrades.RightSource(), scenario.Reference);

        var failure = GoldenText.Check(GoldenText.Lines(GoldenResult.Text(scenario, result)), GoldenPath(scenario), ActualPath(scenario, "async"));

        Assert.True(failure is null, failure);
    }

    // The same cells through the data reader source: the second way rows reach intake.
    [Fact]
    public void The_trades_result_is_the_same_when_the_rows_come_from_a_data_reader()
    {
        var scenario = GoldenTrades.Scenario;
        using var left = GoldenTrades.LeftTable();
        using var right = GoldenTrades.RightTable();
        var result = Reconciler.Run(
            scenario.Compile(),
            RecordSources.FromDataReader("left", left.CreateDataReader, new TabularOptions()),
            RecordSources.FromDataReader("right", right.CreateDataReader, new TabularOptions()),
            scenario.Reference);

        var failure = GoldenText.Check(GoldenText.Lines(GoldenResult.Text(scenario, result)), GoldenPath(scenario), ActualPath(scenario, "reader"));

        Assert.True(failure is null, failure);
    }

    // What the trades inputs are there to cover. If an edit to the inputs drops a case, this says which.
    [Fact]
    public void The_trades_inputs_cover_every_case_they_are_there_for()
    {
        var scenario = GoldenTrades.Scenario;
        var result = GoldenResult.Run(scenario);
        var see = new Seen(result);

        Assert.Equal((Alignment.Matched, Composition.OneToOne, FieldOutcome.Exact, "P1"), Shape(see.Entry("OMS-EXACT")));
        Assert.Equal((Alignment.Matched, Composition.OneToOne, FieldOutcome.WithinTolerance, "P2"), Shape(see.Entry("OMS-WITHIN")));
        Assert.Equal((Alignment.Matched, Composition.OneToOne, FieldOutcome.Break, "P1"), Shape(see.Entry("OMS-BREAK")));
        Assert.Equal(Alignment.LeftOnly, see.Entry("OMS-ORPHAN").Alignment);
        Assert.Equal(Alignment.RightOnly, see.Entry("ST-ALLEGED").Alignment);
        Assert.Equal((Alignment.Ambiguous, 2, 1), (see.Entry("ST-AMB").Alignment, see.Entry("ST-AMB").Left.Length, see.Entry("ST-AMB").Right.Length));
        Assert.Equal((Alignment.SearchIncomplete, "BlockTooLarge"), (see.Entry("ST-BIG").Alignment, see.Entry("ST-BIG").Explanation.Trail[0].Detail));

        Assert.Equal(["DecimalParse"], see.Codes("OMS-BADQTY"), StringComparer.Ordinal);
        Assert.Equal(["PriceParse"], see.Codes("ST-BADPX"), StringComparer.Ordinal);
        Assert.Equal(["DateParse", "RequiredMissing", "UnknownParty"], see.Codes("ST-NOPARTY"), StringComparer.Ordinal);
        Assert.Equal(["RequiredMissing"], see.Codes("OMS-NODATE"), StringComparer.Ordinal);
        Assert.Equal(["DuplicateConflict"], see.Codes("OMS-CONFLICT"), StringComparer.Ordinal);
        Assert.Equal(["DuplicateRowCollapsed"], see.Codes("OMS-TWICE"), StringComparer.Ordinal);
        Assert.Equal(["IncompletePackage"], see.Codes("OMS-HALF-PAY"), StringComparer.Ordinal);
        Assert.Equal(["MissingLifecycleTarget"], see.Codes("ST-LOST-CORR"), StringComparer.Ordinal);
        Assert.All(new[] { "OMS-BADQTY", "ST-BADPX", "OMS-CONFLICT", "OMS-HALF-PAY", "ST-LOST-CORR", "ST-NOPARTY", "OMS-NODATE" }, rowKey => see.Quarantined(rowKey));
        Assert.Equal(2, see.Rows("OMS-CONFLICT").Length);
        Assert.Equal(2, see.Rows("OMS-TWICE").Length);
        Assert.All(see.Rows("OMS-TWICE"), row => Assert.Equal((Disposition.Matched, InputValidity.ValidWithWarnings), (row.Disposition, row.Validity)));
        Assert.Contains(result.Rows, row => row.Disposition is Disposition.Quarantined && row.Diagnostics.Any(diagnostic => diagnostic.Code is "MissingKey"));

        Assert.Equal((Alignment.Matched, Composition.OneToOne | Composition.LifecycleCollapsed, FieldOutcome.Exact, "P1"), Shape(see.Entry("OMS-LIFE")));
        Assert.Equal((Disposition.Suppressed, SuppressionReason.Superseded), see.Fate("ST-LIFE-NEW"));
        Assert.Equal((Disposition.Suppressed, SuppressionReason.CancelEvent), see.Fate("ST-LIFE-CANC"));
        Assert.Equal((Disposition.Suppressed, SuppressionReason.FullyCancelled), see.Fate("ST-GONE-NEW"));

        Assert.Equal((Alignment.Matched, Composition.ManyToOne | Composition.Package, FieldOutcome.Exact, "P1"), Shape(see.Entry("OMS-LEG-PAY")));
        Assert.Equal((Alignment.Matched, Composition.ManyToOne, FieldOutcome.Exact, "P3"), Shape(see.Entry("ST-BLOCK")));
        Assert.Equal(3, see.Entry("ST-BLOCK").Left.Length);

        Assert.Equal((Alignment.Matched, Composition.OneToOne, FieldOutcome.Break, "P4"), Shape(see.Entry("OMS-FILL")));
        Assert.Equal(["Quantity"], see.Diff("OMS-FILL", "Accrued").AttributedTo, StringComparer.Ordinal);
        Assert.Equal(["Quantity", "Accrued"], see.Diff("OMS-FILL", "NetCash").AttributedTo, StringComparer.Ordinal);
        Assert.Equal(["Accrued"], see.Diff("OMS-WITHIN", "NetCash").AttributedTo, StringComparer.Ordinal);
        Assert.Equal((FieldOutcome.WithinTolerance, 1), (see.Diff("OMS-WITHIN", "SettleDate").Outcome, see.Diff("OMS-WITHIN", "SettleDate").Delta.Days));

        Assert.Equal(["", "bonds", "equities", "swaps"], result.Entries.Select(entry => entry.PathId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal), StringComparer.Ordinal);
        Assert.Equal("", see.Entry("OMS-FX").PathId);
        Assert.Equal((FieldOutcome.Break, false, true), (see.Diff("OMS-NOSETTLE", "SettleDate").Outcome, see.Diff("OMS-NOSETTLE", "SettleDate").Left.IsNull, see.Diff("OMS-NOSETTLE", "SettleDate").Right.IsNull));
        Assert.Equal(["P1", "P2", "P3", "P4"], see.CommittingPasses(), StringComparer.Ordinal);
        Assert.Equal((CultureOrigin.Run, CultureOrigin.Side), (result.Run.Reading["left"].Origin, result.Run.Reading["right"].Origin));
        Assert.Equal(scenario.Left.Count + scenario.Right.Count, result.Rows.Length);
    }

    // What the structures inputs add. Each line names the behavior the trades inputs do not reach.
    [Fact]
    public void The_structures_inputs_cover_every_case_they_are_there_for()
    {
        var scenario = GoldenStructures.Scenario;
        var result = GoldenResult.Run(scenario);
        var see = new Seen(result);

        // route.all, and match.sharedRef with its default key.
        Assert.All(result.Entries, entry => Assert.Equal("all", entry.PathId));
        Assert.Equal(("P1", "ACME · EX-1"), (see.Entry("L-ABS").Explanation.CommittedBy, see.Entry("L-ABS").Explanation.Trail[0].Key));

        // A tolerance with two bounds: inside the absolute one, inside the relative one only, and outside both.
        Assert.Equal(("AbsoluteOrRelative", FieldOutcome.WithinTolerance, 0.0004m), (see.Diff("L-ABS", "Price").Tolerance.Value, see.Diff("L-ABS", "Price").Outcome, see.Diff("L-ABS", "Price").Delta.Number));
        Assert.Equal((FieldOutcome.WithinTolerance, 0.15m), (see.Diff("L-REL", "Price").Outcome, see.Diff("L-REL", "Price").Delta.Number));
        Assert.Equal((FieldOutcome.Break, 0.02m), (see.Diff("L-PXB", "Price").Outcome, see.Diff("L-PXB", "Price").Delta.Number));

        // A tolerance with a condition, and a field that is not compared: NotCompared fields are left out of Diffs.
        Assert.Equal(FieldOutcome.WithinTolerance, see.Diff("L-EQ", "Fees").Outcome);
        Assert.Equal(FieldOutcome.Break, see.Diff("L-BD", "Fees").Outcome);
        Assert.DoesNotContain(see.Entry("L-EQ").Diffs, diff => diff.Field.Name is "Accrued");
        Assert.Equal((1.00m, 2.00m), (result.Canonical(see.Entry("L-EQ").Left[0])["Accrued"].Number, result.Canonical(see.Entry("L-EQ").Right[0])["Accrued"].Number));

        // The TradeRef veto: two shared references that differ keep the rows apart; two broker references do not.
        Assert.Equal((Alignment.LeftOnly, Alignment.RightOnly), (see.Entry("L-VETO").Alignment, see.Entry("R-VETO").Alignment));
        Assert.Equal((Alignment.Matched, FieldOutcome.Exact, "P2"), (see.Entry("L-BRK").Alignment, see.Entry("L-BRK").Outcome, see.Entry("L-BRK").Explanation.CommittedBy));

        // Midpoint away from zero: 2.125 is 2.13.
        Assert.Equal((Alignment.Matched, 2.13m), (see.Entry("L-MID").Alignment, result.Canonical(see.Entry("L-MID").Left[0])["Quantity"].Number));

        // match.groupSum with the many rows on the right: OneToMany, with MembersDisagree on a field the group does not agree on.
        Assert.Equal((Alignment.Matched, Composition.OneToMany, "P3", 3), (see.Entry("L-BLK").Alignment, see.Entry("L-BLK").Composition, see.Entry("L-BLK").Explanation.CommittedBy, see.Entry("L-BLK").Right.Length));
        Assert.Contains("MembersDisagree", see.Codes("R-A1"), StringComparer.Ordinal);

        // A contested group and a search that ran out of nodes.
        Assert.Equal((Alignment.Ambiguous, "P3"), (see.Entry("L-TWIN").Alignment, see.Entry("L-TWIN").Explanation.CommittedBy));
        Assert.Equal("BudgetExhausted", see.Entry("L-BUD").Explanation.Trail[0].Detail);

        // A package on the right with summed amounts: OneToMany and Package, fees 1.00 + 2.00 and cash 100.00 + 150.00.
        Assert.Equal((Alignment.Matched, Composition.OneToMany | Composition.Package, FieldOutcome.Exact), (see.Entry("L-FX").Alignment, see.Entry("L-FX").Composition, see.Entry("L-FX").Outcome));
        Assert.Equal((3.00m, 250.00m), (result.Projection(see.Entry("L-FX").Id, Side.Right)["Fees"].Number, result.Projection(see.Entry("L-FX").Id, Side.Right)["NetCash"].Number));
        Assert.Contains("MembersDisagree", see.Codes("R-NEAR"), StringComparer.Ordinal);
        Assert.Contains("AggregateOverflow", see.Codes("R-ON"), StringComparer.Ordinal);
        Assert.Equal(["PackageInconsistent"], see.Codes("R-BN"), StringComparer.Ordinal);

        // A lifecycle where the correction points at the new event, and the three ways a chain fails.
        Assert.Equal((Alignment.Matched, Composition.OneToOne | Composition.LifecycleCollapsed), (see.Entry("L-LC").Alignment, see.Entry("L-LC").Composition));
        Assert.Equal((Disposition.Suppressed, SuppressionReason.Superseded), see.Fate("L-LN"));
        Assert.Equal(["LifecycleCycle"], see.Codes("L-CY1"), StringComparer.Ordinal);
        Assert.Equal(["LifecycleConflict"], see.Codes("L-K1"), StringComparer.Ordinal);
        Assert.Equal(["UndeterminedSide"], see.Codes("L-Q0"), StringComparer.Ordinal);
        Assert.Equal(["ChainMemberQuarantined"], see.Codes("L-Q1"), StringComparer.Ordinal);

        // Invalid input the trades inputs do not have.
        Assert.Equal(["SideSignConflict"], see.Codes("R-SIGN"), StringComparer.Ordinal);
        Assert.Equal(["UnknownSymbol"], see.Codes("R-WHO"), StringComparer.Ordinal);
        Assert.Equal(["FloatValue"], see.Codes("R-FLOAT"), StringComparer.Ordinal);
        Assert.All(new[] { "L-CY1", "L-CY2", "L-K0", "L-K1", "L-K2", "L-Q0", "L-Q1", "R-BN", "R-BF", "R-SIGN", "R-WHO", "R-FLOAT" }, rowKey => see.Quarantined(rowKey));

        Assert.Equal(["P1", "P2", "P3"], see.CommittingPasses(), StringComparer.Ordinal);
        Assert.Equal(scenario.Left.Count + scenario.Right.Count, result.Rows.Length);
    }

    [Fact]
    public void A_changed_result_fails_with_the_first_differing_lines_and_never_rewrites_the_golden_file()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Goldens", "proof");
        Directory.CreateDirectory(folder);
        var goldenPath = Path.Combine(folder, "sample.txt");
        var actualPath = Path.Combine(folder, "sample.actual.txt");
        string[] golden = ["[summary]", "Matched=3", "Break=1", "[rows]", "row left:A#0 disposition=Matched"];
        string[] changed = ["[summary]", "Matched=3", "Break=2", "[rows]", "row left:A#0 disposition=LeftOnly", "row left:B#1 disposition=LeftOnly"];
        File.WriteAllLines(goldenPath, golden);
        var committed = File.ReadAllText(goldenPath);
        File.Delete(actualPath);

        var failure = GoldenText.Check(changed, goldenPath, actualPath);

        Assert.NotNull(failure);
        Assert.Contains("3 lines differ, of 5 in the golden file and 6 now.", failure, StringComparison.Ordinal);
        Assert.Contains("line 3\n  golden: Break=1\n  actual: Break=2", failure, StringComparison.Ordinal);
        Assert.Contains("line 5\n  golden: row left:A#0 disposition=Matched\n  actual: row left:A#0 disposition=LeftOnly", failure, StringComparison.Ordinal);
        Assert.Contains("line 6\n  golden: <no line>\n  actual: row left:B#1 disposition=LeftOnly", failure, StringComparison.Ordinal);
        Assert.Contains(goldenPath, failure, StringComparison.Ordinal);
        Assert.Contains(actualPath, failure, StringComparison.Ordinal);
        Assert.Contains("Nothing rewrites the golden file for you.", failure, StringComparison.Ordinal);
        Assert.Equal(committed, File.ReadAllText(goldenPath));
        Assert.Equal(changed, GoldenText.Read(actualPath));
        Assert.Null(GoldenText.Check(golden, goldenPath, actualPath));
    }

    [Fact]
    public void A_missing_golden_file_fails_and_is_not_created()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Goldens", "proof");
        Directory.CreateDirectory(folder);
        var goldenPath = Path.Combine(folder, "absent.txt");
        File.Delete(goldenPath);

        var failure = GoldenText.Check(["[summary]"], goldenPath, Path.Combine(folder, "absent.actual.txt"));

        Assert.NotNull(failure);
        Assert.Contains("is missing", failure, StringComparison.Ordinal);
        Assert.False(File.Exists(goldenPath));
    }

    private static GoldenScenario Scenario(string name) =>
        name switch
        {
            "trades" => GoldenTrades.Scenario,
            "structures" => GoldenStructures.Scenario,
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "There is no such golden scenario."),
        };

    private static string GoldenPath(GoldenScenario scenario) =>
        Path.Combine(ProfileCorpus.Source, "RecDiffy.Tests", "Goldens", $"golden-{scenario.Name}.txt");

    private static string ActualPath(GoldenScenario scenario, string run) =>
        Path.Combine(AppContext.BaseDirectory, "Goldens", $"golden-{scenario.Name}.{run}.actual.txt");

    private static (Alignment Alignment, Composition Composition, FieldOutcome Outcome, string? CommittedBy) Shape(ResultEntry entry) =>
        (entry.Alignment, entry.Composition, entry.Outcome, entry.Explanation.CommittedBy);

    // A Fisher-Yates shuffle with a fixed seed: position i of the shuffled input holds row Shuffled[i] of the fixed input.
    private static int[] Shuffled(int count, int seed)
    {
        var order = Enumerable.Range(0, count).ToArray();
        var random = new Random(seed);
        for (var index = order.Length - 1; index > 0; index--)
        {
            var swap = random.Next(index + 1);
            (order[index], order[swap]) = (order[swap], order[index]);
        }

        return order;
    }

    private sealed class Seen(IReconciliationResult result)
    {
        public ResultEntry Entry(string rowKey) =>
            result.Entries.Single(entry => entry.Left.Concat(entry.Right).Any(member => member.RowKey == rowKey));

        public RowResult[] Rows(string rowKey) => [.. result.Rows.Where(row => row.Row.RowKey == rowKey)];

        public string[] Codes(string rowKey) =>
            [.. Rows(rowKey).SelectMany(row => row.Diagnostics).Select(diagnostic => diagnostic.Code).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

        public FieldDiff Diff(string rowKey, string field) => Entry(rowKey).Diffs.Single(diff => diff.Field.Name == field);

        public (Disposition Disposition, SuppressionReason? Suppression) Fate(string rowKey) => (Rows(rowKey)[0].Disposition, Rows(rowKey)[0].Suppression);

        public void Quarantined(string rowKey) =>
            Assert.All(Rows(rowKey), row => Assert.Equal((Disposition.Quarantined, InputValidity.Invalid, (GroupId?)null), (row.Disposition, row.Validity, row.EntryId)));

        public IEnumerable<string> CommittingPasses() =>
            result.Entries.Where(entry => entry.Alignment is Alignment.Matched).Select(entry => entry.Explanation.CommittedBy).OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
    }
}
