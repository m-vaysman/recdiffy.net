using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCVerdictHarness;

namespace RecDiffy.Tests;

// C7. A conserved sum may declare a tolerance. A match.groupSum pass that conserves Quantity at scale 2 finds no group for
// 3 x 33.33 against 100.00, because the members sum to 99.99, not 100.00. (Format version 2 refuses 33.333 itself, C7b.) In format
// version 2 the pass may write "conserveTolerance": { "Quantity": "0.01" }. A group is then any subset whose sum is within
// that distance of the one side's value. Nothing else changes: with no tolerance, or a tolerance of 0, and in version 1,
// the pass searches for exact sums as it always did.
public class SemanticsGroupC7Tests
{
    private const string Header = "Id,Sym,Qty\n";

    private const string B5Left = Header + "L1,ABC,33.33\nL2,ABC,33.33\nL3,ABC,33.33";

    private const string B5Right = Header + "R1,ABC,100.00";

    private static string Pass(string members = "", string conserve = "[ \"Quantity\" ]", string many = "left") =>
        "{ \"id\": \"G1\", \"pass\": \"match.groupSum\", \"block\": [ \"Instrument\" ], \"conserve\": " + conserve + ", \"many\": \"" + many + "\""
        + (members.Length is 0 ? "" : ", " + members) + " }";

    private static string Path(string pass, string diffFields = "") =>
        "{ \"id\": \"all\", \"route\": { \"rule\": \"route.all\" },\n    \"passes\": [ " + pass + " ],\n    \"diff\": { \"fields\": { " + diffFields + " } } }";

    private static string Profile(int version, string members = "", string diffFields = "", string conserve = "[ \"Quantity\" ]", int scale = 2, string? pass = null) =>
        Document(
            version,
            [InstrumentField, Field("Quantity", "Decimal", "Economic", scale)],
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            "Id,Sym,Qty",
            Path(pass ?? Pass(members, conserve), diffFields));

    private static string Tolerance(string value) => "\"conserveTolerance\": { \"Quantity\": " + value + " }";

    private static CompiledProfile Compile(ProfileDocument document) =>
        Reconciler.Compile(document, TradingRulePack.AddTo(RuleRegistry.CreateCore()));

    private static IReconciliationResult Run(string json, string left, string right, SearchLimits? limits = null, RunOptions? options = null)
    {
        var document = ProfileDocument.Parse(json);
        var compiled = Compile(limits is null ? document : document with { Limits = limits });
        return Reconciler.Run(compiled, Source("left", left), Source("right", right), ReferenceDataSet.Empty, options);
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

    private static IReadOnlyList<ProfileError> Refusal(string json) =>
        Assert.Throws<ProfileCompileException>(() => Compile(ProfileDocument.Parse(json))).Errors;

    private static string Alignments(IReconciliationResult result) =>
        string.Join(",", result.Entries.Select(entry => entry.Alignment.ToString()).Order(StringComparer.Ordinal));

    private static string Members(ResultEntry entry) =>
        string.Join("+", entry.Left.Concat(entry.Right).Select(member => member.RowKey).Order(StringComparer.Ordinal));

    // B5. Version 1, and version 2 that declares nothing, find no group.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void B5_without_a_declaration_is_unmatched_as_it_always_was(int version)
    {
        var result = Run(Profile(version), B5Left, B5Right);

        Assert.Equal("LeftOnly,LeftOnly,LeftOnly,RightOnly", Alignments(result));
    }

    [Fact]
    public void B5_with_a_declared_tolerance_is_one_many_to_one_match_that_shows_the_tolerance()
    {
        var result = Run(Profile(2, Tolerance("\"0.01\"")), B5Left, B5Right);

        var entry = Assert.Single(result.Entries);
        var diff = Assert.Single(entry.Diffs);
        Assert.Equal(Alignment.Matched, entry.Alignment);
        Assert.Equal(Composition.ManyToOne, entry.Composition);
        Assert.Equal("L1+L2+L3+R1", Members(entry));
        Assert.Equal(FieldOutcome.WithinTolerance, entry.Outcome);
        Assert.Equal("Quantity", diff.Field.Name);
        Assert.Equal(FieldOutcome.WithinTolerance, diff.Outcome);
        Assert.Equal((DeltaKind.Number, 0.01m), (diff.Delta.Kind, diff.Delta.Number));
        Assert.Equal(99.99m, diff.Left.Number);
        Assert.Equal(100.00m, diff.Right.Number);
        Assert.Equal("ConserveAbsolute", diff.Tolerance.Value);
        Assert.Equal((0, 1, 0), (result.Summary.Exact, result.Summary.WithinTolerance, result.Summary.Break));
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("\"0.01\"")]
    [InlineData("\"0.010\"")]
    [InlineData("0.02")]
    public void The_tolerance_is_a_json_number_or_invariant_text(string value)
    {
        var result = Run(Profile(2, Tolerance(value)), B5Left, B5Right);

        Assert.Equal("Matched", Alignments(result));
    }

    [Fact]
    public void A_distance_past_the_tolerance_is_not_a_group()
    {
        var result = Run(Profile(2, Tolerance("0.01")), Header + "L1,ABC,33.33\nL2,ABC,33.33\nL3,ABC,33.33", Header + "R1,ABC,100.02");

        Assert.Equal("LeftOnly,LeftOnly,LeftOnly,RightOnly", Alignments(result));
    }

    [Fact]
    public void The_tolerance_is_inclusive_on_both_sides_of_the_value()
    {
        var below = Run(Profile(2, Tolerance("0.01")), Header + "L1,ABC,60.00\nL2,ABC,39.99", Header + "R1,ABC,100.00");
        var above = Run(Profile(2, Tolerance("0.01")), Header + "L1,ABC,60.00\nL2,ABC,40.01", Header + "R1,ABC,100.00");

        Assert.Equal(("Matched", FieldOutcome.WithinTolerance, 0.01m), (Alignments(below), Assert.Single(below.Entries).Outcome, Assert.Single(Assert.Single(below.Entries).Diffs).Delta.Number));
        Assert.Equal(("Matched", FieldOutcome.WithinTolerance, -0.01m), (Alignments(above), Assert.Single(above.Entries).Outcome, Assert.Single(Assert.Single(above.Entries).Diffs).Delta.Number));
    }

    [Fact]
    public void A_group_whose_sum_is_exact_is_exact_and_shows_no_difference()
    {
        var result = Run(Profile(2, Tolerance("0.05")), Header + "L1,ABC,60.00\nL2,ABC,40.00", Header + "R1,ABC,100.00");

        var entry = Assert.Single(result.Entries);
        Assert.Equal((Alignment.Matched, FieldOutcome.Exact), (entry.Alignment, entry.Outcome));
        Assert.Empty(entry.Diffs);
    }

    [Fact]
    public void A_tolerance_of_nothing_declared_or_zero_is_the_exact_search_and_the_same_plan_and_hash()
    {
        var undeclared = Compile(ProfileDocument.Parse(Profile(2)));
        var zero = Compile(ProfileDocument.Parse(Profile(2, Tolerance("0"))));
        var zeroText = Compile(ProfileDocument.Parse(Profile(2, Tolerance("\"0.00\""))));
        var empty = Compile(ProfileDocument.Parse(Profile(2, "\"conserveTolerance\": { }")));

        Assert.Equal(undeclared.Hash, zero.Hash, StringComparer.Ordinal);
        Assert.Equal(undeclared.Hash, zeroText.Hash, StringComparer.Ordinal);
        Assert.Equal(undeclared.Hash, empty.Hash, StringComparer.Ordinal);
        Assert.Empty(Assert.Single(zero.Plan.Paths).Passes[0].ConserveTolerance);
        Assert.Equal("LeftOnly,LeftOnly,LeftOnly,RightOnly", Alignments(Run(Profile(2, Tolerance("0")), B5Left, B5Right)));
    }

    // Version 1 reads no such member. It is reported, as combine is, and the run is the exact search.
    [Fact]
    public void Version_one_ignores_the_member_reports_it_and_keeps_its_hash_and_its_result()
    {
        var with = Profile(1, Tolerance("0.01"));
        var without = Profile(1);

        var diagnostic = Assert.Single(ProfileDocument.Parse(with).Diagnostics);

        Assert.Equal((ProfileDiagnosticCodes.UnknownMember, "paths[0].passes[0].conserveTolerance"), (diagnostic.Code, diagnostic.Path));
        Assert.Null(ProfileDocument.Parse(with).Paths[0].Passes[0].ConserveTolerance);
        Assert.Equal(Compile(ProfileDocument.Parse(without)).Hash, Compile(ProfileDocument.Parse(with)).Hash, StringComparer.Ordinal);
        Assert.Equal("LeftOnly,LeftOnly,LeftOnly,RightOnly", Alignments(Run(with, B5Left, B5Right)));
    }

    [Fact]
    public void A_document_built_in_code_with_the_member_in_version_one_is_refused()
    {
        var document = ProfileDocument.Parse(Profile(1));
        var pass = document.Paths[0].Passes[0] with { ConserveTolerance = new Dictionary<string, decimal>(StringComparer.Ordinal) { ["Quantity"] = 0.01m } };
        var changed = document with { Paths = [document.Paths[0] with { Passes = [pass] }] };

        var error = Assert.Single(Assert.Throws<ProfileCompileException>(() => Compile(changed)).Errors);

        Assert.Equal("ConserveToleranceNeedsVersion2", error.Code);
        Assert.Contains("Path 'all' pass 'G1'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_tolerance_on_a_field_the_pass_does_not_conserve_is_refused_by_name()
    {
        var json = Profile(2, "\"conserveTolerance\": { \"Quantity\": 0.01, \"Fees\": 0.01 }");

        var error = Assert.Single(Refusal(json));

        Assert.Equal("ConserveToleranceUnknownField", error.Code);
        Assert.Contains("Path 'all' pass 'G1' conserveTolerance.Fees", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_tolerance_on_a_pass_that_conserves_nothing_it_names_is_refused_even_for_a_declared_field()
    {
        var pair = Document(
            2,
            [InstrumentField, Field("Quantity", "Decimal", "Economic", 2), Field("Fees", "Decimal", "Economic", 2)],
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            "Id,Sym,Qty",
            Path(Pass(Tolerance("0.01"), "[ \"Fees\" ]"), "\"Quantity\": { \"combine\": \"sum\" }"));

        Assert.Contains(Refusal(pair), error => error.Code is "ConserveToleranceUnknownField");
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("\"-0.01\"")]
    public void A_negative_tolerance_is_refused_by_name(string value)
    {
        var error = Assert.Single(Refusal(Profile(2, Tolerance(value))));

        Assert.Equal("ConserveToleranceNegative", error.Code);
        Assert.Contains("-0.01", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"a penny\"")]
    [InlineData("\"0,01\"")]
    [InlineData("\"1e-2\"")]
    [InlineData("\"\"")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("[ 0.01 ]")]
    public void A_tolerance_that_is_not_a_number_is_refused_by_name(string value)
    {
        var error = Assert.Single(Assert.Throws<ProfileCompileException>(() => ProfileDocument.Parse(Profile(2, Tolerance(value)))).Errors);

        Assert.Equal("ConserveToleranceNotNumber", error.Code);
        Assert.Contains("conserveTolerance.Quantity", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_tolerance_that_is_not_an_object_is_a_wrong_type_the_strict_reader_refuses()
    {
        var error = Assert.Single(Refusal(Profile(2, "\"conserveTolerance\": 0.01")));

        Assert.Equal(ProfileDiagnosticCodes.WrongType, error.Code);
    }

    [Theory]
    [InlineData("0.005", 2)]
    [InlineData("0.015", 2)]
    [InlineData("0.1", 0)]
    [InlineData("1.5", 0)]
    public void A_tolerance_finer_than_the_scale_is_refused_because_it_would_read_as_something_else(string value, int scale)
    {
        var error = Assert.Single(Refusal(Profile(2, Tolerance(value), scale: scale)));

        Assert.Equal("ConserveToleranceBeyondScale", error.Code);
        Assert.Contains("decimal places", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_tolerance_the_scale_can_hold_is_accepted_at_every_scale()
    {
        Assert.NotNull(Compile(ProfileDocument.Parse(Profile(2, Tolerance("2"), scale: 0))));
        Assert.NotNull(Compile(ProfileDocument.Parse(Profile(2, Tolerance("0.0005"), scale: 4))));
        Assert.NotNull(Compile(ProfileDocument.Parse(Profile(2, Tolerance("0.50"), scale: 2))));
    }

    [Fact]
    public void A_conserved_field_declares_one_tolerance_not_two()
    {
        var json = Profile(2, Tolerance("0.01"), "\"Quantity\": { \"tolerance\": { \"absolute\": 0.05 } }");

        var error = Assert.Single(Refusal(json));

        Assert.Equal("ConserveToleranceWithFieldTolerance", error.Code);
        Assert.Contains("Absolute", error.Message, StringComparison.Ordinal);
    }

    // Two subsets within the tolerance, one of them exact: the engine reports the ambiguity it reports for two exact solutions.
    [Fact]
    public void Two_groups_within_the_tolerance_are_ambiguous_and_an_exact_one_does_not_win()
    {
        var left = Header + "L1,ABC,60.00\nL2,ABC,40.00\nL3,ABC,40.01";
        var right = Header + "R1,ABC,100.00";

        var exactOnly = Run(Profile(2), left, right);
        var tolerant = Run(Profile(2, Tolerance("0.01")), left, right);

        Assert.Equal("LeftOnly,Matched", Alignments(exactOnly));
        Assert.Equal("L1+L2+R1", Members(Assert.Single(exactOnly.Entries, entry => entry.Alignment is Alignment.Matched)));
        Assert.Equal("Ambiguous", Alignments(tolerant));
        Assert.Equal("L1+L2+L3+R1", Members(Assert.Single(tolerant.Entries)));
    }

    [Fact]
    public void Two_targets_that_draw_the_same_rows_within_the_tolerance_are_ambiguous()
    {
        var left = Header + "L1,ABC,60.00\nL2,ABC,40.00";
        var right = Header + "R1,ABC,100.00\nR2,ABC,100.01";

        var exactOnly = Run(Profile(2), left, right);
        var tolerant = Run(Profile(2, Tolerance("0.01")), left, right);

        Assert.Equal("Matched,RightOnly", Alignments(exactOnly));
        Assert.Equal("Ambiguous", Alignments(tolerant));
        Assert.Equal("L1+L2+R1+R2", Members(Assert.Single(tolerant.Entries)));
    }

    [Fact]
    public void Part_of_a_class_of_equal_rows_is_ambiguous_with_a_tolerance_as_it_is_without()
    {
        var left = Header + "L1,ABC,50.00\nL2,ABC,50.00\nL3,ABC,50.00";

        var exact = Run(Profile(2), left, Header + "R1,ABC,100.00");
        var tolerant = Run(Profile(2, Tolerance("0.01")), left, Header + "R1,ABC,100.01");

        Assert.Equal("Ambiguous", Alignments(exact));
        Assert.Equal("Ambiguous", Alignments(tolerant));
    }

    // A budget that runs out is SearchIncomplete, and that is what the exact search gives for the same budget.
    [Fact]
    public void A_budget_that_runs_out_is_search_incomplete_not_a_miss()
    {
        var left = Header + "L1,ABC,10.00\nL2,ABC,20.00\nL3,ABC,30.00\nL4,ABC,40.00\nL5,ABC,50.00";
        var right = Header + "R1,ABC,60.01";
        var tight = new SearchLimits(8, 24, 8, 4);

        var tolerant = Run(Profile(2, Tolerance("0.01")), left, right, tight);
        var exact = Run(Profile(2), left, right, tight);
        var enough = Run(Profile(2, Tolerance("0.01")), left, right);

        Assert.Equal("SearchIncomplete", Alignments(tolerant));
        Assert.Equal("SearchIncomplete", Alignments(exact));
        Assert.Equal("Ambiguous,LeftOnly", Alignments(enough));
    }

    [Fact]
    public void A_group_larger_than_the_size_limit_is_not_found_and_one_inside_it_is()
    {
        var left = Header + "L1,ABC,25.00\nL2,ABC,25.00\nL3,ABC,25.00\nL4,ABC,24.99";
        var right = Header + "R1,ABC,100.00";

        var small = Run(Profile(2, Tolerance("0.01")), left, right, new SearchLimits(3, 24, 8, 250_000));
        var fits = Run(Profile(2, Tolerance("0.01")), left, right, new SearchLimits(4, 24, 8, 250_000));

        Assert.Equal("LeftOnly,LeftOnly,LeftOnly,LeftOnly,RightOnly", Alignments(small));
        Assert.Equal("Matched", Alignments(fits));
    }

    [Fact]
    public void One_row_is_not_a_group_even_within_the_tolerance()
    {
        var result = Run(Profile(2, Tolerance("0.01")), Header + "L1,ABC,99.99", Header + "R1,ABC,100.00");

        Assert.Equal("LeftOnly,RightOnly", Alignments(result));
    }

    [Fact]
    public void The_many_side_may_be_the_right()
    {
        var json = Profile(2, Tolerance("0.01"), pass: Pass(Tolerance("0.01"), many: "right"));

        var result = Run(json, Header + "L1,ABC,100.00", Header + "R1,ABC,60.00\nR2,ABC,39.99");

        var entry = Assert.Single(result.Entries);
        Assert.Equal((Alignment.Matched, Composition.OneToMany, FieldOutcome.WithinTolerance), (entry.Alignment, entry.Composition, entry.Outcome));
        Assert.Equal("ConserveAbsolute", Assert.Single(entry.Diffs).Tolerance.Value);
    }

    // The tolerance belongs to the pass that declares it. An earlier pass that declares none commits an exact group as ever, and
    // the entry it commits carries no tolerance.
    [Fact]
    public void A_pass_that_declares_no_tolerance_beside_one_that_does_keeps_its_exact_search_and_its_diff()
    {
        var passes = Pass().Replace("\"G1\"", "\"G0\"", StringComparison.Ordinal) + ", " + Pass(Tolerance("0.01"));
        var json = Document(
            2,
            [InstrumentField, Field("Quantity", "Decimal", "Economic", 2)],
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            Side([InstrumentRule], [Number("Qty", "Quantity")]),
            "Id,Sym,Qty",
            Path(passes));

        var result = Run(json, B5Left + "\nL4,DEF,60.00\nL5,DEF,40.00", B5Right + "\nR2,DEF,100.00");

        var exact = Assert.Single(result.Entries, entry => entry.Explanation.CommittedBy is "G0");
        var tolerant = Assert.Single(result.Entries, entry => entry.Explanation.CommittedBy is "G1");
        Assert.Equal(("L4+L5+R2", FieldOutcome.Exact), (Members(exact), exact.Outcome));
        Assert.Empty(exact.Diffs);
        Assert.Equal(("L1+L2+L3+R1", FieldOutcome.WithinTolerance), (Members(tolerant), tolerant.Outcome));
        Assert.Equal("ConserveAbsolute", Assert.Single(tolerant.Diffs).Tolerance.Value);
    }

    [Fact]
    public void The_result_does_not_depend_on_row_order_or_on_parallelism()
    {
        var lefts = new[]
        {
            Header + "L1,ABC,60.00\nL2,ABC,40.00\nL3,ABC,40.01\nL4,DEF,33.33\nL5,DEF,33.33\nL6,DEF,33.33",
            Header + "L6,DEF,33.33\nL3,ABC,40.01\nL5,DEF,33.33\nL1,ABC,60.00\nL4,DEF,33.33\nL2,ABC,40.00",
        };
        var rights = new[]
        {
            Header + "R1,ABC,100.00\nR2,DEF,100.00",
            Header + "R2,DEF,100.00\nR1,ABC,100.00",
        };
        var json = Profile(2, Tolerance("0.01"));

        var shapes = lefts.SelectMany(left => rights.SelectMany(right => new[] { 1, 4 }.Select(degree =>
        {
            var result = Run(json, left, right, options: new RunOptions(degree));
            return string.Join(" | ", result.Entries.Select(entry => $"{entry.Alignment}:{Members(entry)}:{(entry.Alignment is Alignment.Matched ? entry.Outcome.ToString() : "")}").Order(StringComparer.Ordinal));
        }))).Distinct(StringComparer.Ordinal).ToArray();

        Assert.Single(shapes);
        Assert.Equal("Ambiguous:L1+L2+L3+R1: | Matched:L4+L5+L6+R2:WithinTolerance", shapes[0]);
    }

    [Fact]
    public void The_plan_the_hash_and_the_writer_carry_the_member()
    {
        var json = Profile(2, Tolerance("0.01"));
        var document = ProfileDocument.Parse(json);
        var compiled = Compile(document);
        var other = Compile(ProfileDocument.Parse(Profile(2, Tolerance("0.02"))));
        var none = Compile(ProfileDocument.Parse(Profile(2)));

        var written = document.ToJson();
        var reread = ProfileDocument.Parse(written);

        var pass = Assert.Single(Assert.Single(compiled.Plan.Paths).Passes);
        Assert.Equal(new Dictionary<string, decimal>(StringComparer.Ordinal) { ["Quantity"] = 0.01m }, pass.ConserveTolerance);
        Assert.Empty(Assert.Single(none.Plan.Paths).Passes[0].ConserveTolerance);
        Assert.NotEqual(none.Hash, compiled.Hash, StringComparer.Ordinal);
        Assert.NotEqual(other.Hash, compiled.Hash, StringComparer.Ordinal);
        Assert.Contains("\"conserveTolerance\"", written, StringComparison.Ordinal);
        Assert.Equal(0.01m, reread.Paths[0].Passes[0].ConserveTolerance!["Quantity"]);
        Assert.Equal(compiled.Hash, Compile(reread).Hash, StringComparer.Ordinal);
        Assert.Equal(written, reread.ToJson(), StringComparer.Ordinal);
        Assert.Empty(reread.Diagnostics);
    }

    [Fact]
    public void A_pair_pass_and_a_version_one_plan_list_no_tolerance()
    {
        var one = Compile(ProfileDocument.Parse(Profile(1)));
        var pair = Compile(ProfileDocument.Parse(SemanticsGroupCHarness.Build(2, passes: "{ \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"TradeId\" ] }")));

        Assert.All(one.Plan.Paths.SelectMany(path => path.Passes), pass => Assert.Empty(pass.ConserveTolerance));
        Assert.All(pair.Plan.Paths.SelectMany(path => path.Passes), pass => Assert.Empty(pass.ConserveTolerance));
    }

    [Fact]
    public void The_tolerance_is_read_with_the_invariant_culture()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            var document = ProfileDocument.Parse(Profile(2, Tolerance("\"0.01\"")));

            Assert.Equal(0.01m, document.Paths[0].Passes[0].ConserveTolerance!["Quantity"]);
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }
}
