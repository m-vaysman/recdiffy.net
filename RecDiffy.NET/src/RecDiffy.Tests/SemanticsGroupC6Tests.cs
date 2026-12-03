using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCVerdictHarness;

namespace RecDiffy.Tests;

// C6. Combining is declared. When an entry holds several rows on a side, version 1 sums every compared decimal the pass did
// not match on. Under version 2 only a field the profile declares a way to combine is combined: a pass declares one, its
// conserved fields are summed. Any other compared decimal is left out of the entry and the result says so (NotCombined).
public class SemanticsGroupC6Tests
{
    private static (ResultEntry V1, ResultEntry V2) Both(Func<int, string> profile, string left, string right) =>
        (Matched(Run(profile(1), left, right)), Matched(Run(profile(2), left, right)));

    private const string Header = "Id,Sym,Qty,Fee,Px\n";

    private static string LeftOut(ResultEntry entry) =>
        string.Join(",", entry.Evidence.Where(item => item.State is EvidenceState.NotCombined).Select(item => item.Field.Name).OrderBy(name => name, StringComparer.Ordinal));

    private static string NamesOf(string[] fields) => string.Join(", ", fields.Select(field => "\"" + field.Split('"')[3] + "\": { \"combine\": \"none\" }"));

    // Every extra field declares "none" unless the test says how it is combined.
    private static string Group(int version, string[] extraFields, string[] extraParse, string header = "Id,Sym,Qty,Fee,Px", string? diffFields = null) => Document(
        version,
        [InstrumentField, Field("Quantity", "Decimal", "Economic", 0), .. extraFields],
        Side([InstrumentRule], [Number("Qty", "Quantity"), .. extraParse]),
        Side([InstrumentRule], [Number("Qty", "Quantity"), .. extraParse]),
        header,
        GroupPath("[ \"Instrument\" ]", "[ \"Quantity\" ]", diffFields ?? NamesOf(extraFields)));

    private static string WithFees(int version) => Group(version, [Field("Fees", "Decimal", "Economic", 2)], [Number("Fee", "Fees")], "Id,Sym,Qty,Fee");

    // B1. Fees is summed in version 1 and the sums differ. Version 2 declares "none": fees are left out of combined entries.
    [Fact]
    public void B1_a_field_nothing_declares_is_a_break_in_version_1_and_left_out_in_version_2()
    {
        var (v1, v2) = Both(WithFees, "Id,Sym,Qty,Fee\nL1,ABC,40,5.00\nL2,ABC,60,5.00", "Id,Sym,Qty,Fee\nR1,ABC,100,7.00");

        Assert.Equal(FieldOutcome.Break, v1.Outcome);
        Assert.Equal("Fees:Break:None:NotEmpty:NotEmpty", Diffs(v1));

        Assert.Equal(FieldOutcome.Exact, v2.Outcome);
        Assert.Empty(v2.Diffs);
        Assert.Equal("Fees", LeftOut(v2));
        Assert.Equal((3, 2), (v2.FieldsCompared, v2.FieldsMeasured));
    }

    // B1b. The sums happen to agree in version 1, by coincidence. Version 2 does not claim it.
    [Fact]
    public void B1b_a_sum_that_agrees_by_coincidence_is_exact_in_version_1_and_not_claimed_in_version_2()
    {
        var (v1, v2) = Both(WithFees, "Id,Sym,Qty,Fee\nL1,ABC,40,3.00\nL2,ABC,60,4.00", "Id,Sym,Qty,Fee\nR1,ABC,100,7.00");

        Assert.Equal(FieldOutcome.Exact, v1.Outcome);
        Assert.Empty(v1.Evidence);
        Assert.Equal(FieldOutcome.Exact, v2.Outcome);
        Assert.Equal(EvidenceState.NotCombined, Assert.Single(v2.Evidence).State);
    }

    // B2. Two undeclared decimals, and the conserved one is the only comparison left.
    [Fact]
    public void B2_every_undeclared_decimal_is_left_out_and_the_conserved_field_is_still_compared()
    {
        string Profile(int version) => Group(version, [Field("Fees", "Decimal", "Economic", 2), Field("Price", "Decimal", "Economic", 4)], [Number("Fee", "Fees"), Number("Px", "Price")]);

        var (v1, v2) = Both(Profile, Header + "L1,ABC,40,1.00,9.0000\nL2,ABC,60,1.00,9.0000", Header + "R1,ABC,100,5.00,1.0000");

        Assert.Equal(FieldOutcome.Break, v1.Outcome);
        Assert.Equal(FieldOutcome.Exact, v2.Outcome);
        Assert.Equal("Fees,Price", LeftOut(v2));
        Assert.Equal((4, 2), (v2.FieldsCompared, v2.FieldsMeasured));
    }

    // B3. Any undeclared field is left out of a combined entry, a text as much as a number. Declared "same", it must hold one value.
    private static string WithCurrency(int version, string diffFields = "\"Ccy\": { \"combine\": \"none\" }") => Document(
        version,
        [InstrumentField, Field("Quantity", "Decimal", "Economic", 0), "{ \"name\": \"Ccy\", \"type\": \"Symbol\", \"role\": \"Economic\" }"],
        Side([InstrumentRule, Symbol("Ccy", "Ccy")], [Number("Qty", "Quantity")]),
        Side([InstrumentRule, Symbol("Ccy", "Ccy")], [Number("Qty", "Quantity")]),
        "Id,Sym,Qty,Ccy",
        GroupPath("[ \"Instrument\" ]", "[ \"Quantity\" ]", diffFields));

    private const string SameCcy = "\"Ccy\": { \"combine\": \"same\" }";

    [Fact]
    public void B3_a_text_declared_none_is_left_out_and_a_text_declared_same_is_compared()
    {
        var agree = "Id,Sym,Qty,Ccy\nL1,ABC,40,USD\nL2,ABC,60,USD";
        var differ = "Id,Sym,Qty,Ccy\nL1,ABC,40,USD\nL2,ABC,60,EUR";
        var right = "Id,Sym,Qty,Ccy\nR1,ABC,100,GBP";

        var (undeclared1, undeclared2) = Both(version => WithCurrency(version), differ, right);
        var (agree1, agree2) = Both(version => WithCurrency(version, SameCcy), agree, "Id,Sym,Qty,Ccy\nR1,ABC,100,USD");
        var (differ1, differ2) = Both(version => WithCurrency(version, SameCcy), differ, right);

        Assert.Equal((FieldOutcome.Break, FieldOutcome.Exact), (undeclared1.Outcome, undeclared2.Outcome));
        Assert.Equal("Ccy", LeftOut(undeclared2));
        Assert.Equal((FieldOutcome.Exact, FieldOutcome.Exact), (agree1.Outcome, agree2.Outcome));
        Assert.Equal(string.Empty, LeftOut(agree2));
        Assert.Equal((FieldOutcome.Break, FieldOutcome.Break), (differ1.Outcome, differ2.Outcome));
    }

    // B4. Two passes, each conserving a different field. A field one pass conserves and the other does not has to say how it is combined.
    private static string TwoPasses(int version, string diffFields = "") =>
        Document(
            version,
            [InstrumentField, Field("Quantity", "Decimal", "Economic", 0), Field("Fees", "Decimal", "Economic", 2)],
            Side([InstrumentRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            Side([InstrumentRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            "Id,Sym,Qty,Fee",
            "{ \"id\": \"all\", \"route\": { \"rule\": \"route.all\" },\n"
            + "    \"passes\": [ { \"id\": \"G1\", \"pass\": \"match.groupSum\", \"block\": [ \"Instrument\" ], \"conserve\": [ \"Quantity\" ], \"many\": \"left\" },\n"
            + "                  { \"id\": \"G2\", \"pass\": \"match.groupSum\", \"block\": [ \"Instrument\" ], \"conserve\": [ \"Fees\" ], \"many\": \"left\" } ],\n"
            + "    \"diff\": { \"fields\": { " + diffFields + " } } }");

    private const string BothSummed = "\"Quantity\": { \"combine\": \"sum\" }, \"Fees\": { \"combine\": \"sum\" }";

    [Fact]
    public void B4_two_group_passes_that_each_conserve_one_field_are_refused_until_both_fields_declare_a_way_to_combine()
    {
        var refusal = SemanticsGroupCHarness.Refusal(TwoPasses(2));

        var quantity = Assert.Single(refusal, error => error.Code == "MissingCombine" && error.Message.Contains("'Quantity'", StringComparison.Ordinal));
        Assert.Contains("pass 'G2'", quantity.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("'G1'", quantity.Message, StringComparison.Ordinal);
        var fees = Assert.Single(refusal, error => error.Code == "MissingCombine" && error.Message.Contains("'Fees'", StringComparison.Ordinal));
        Assert.Contains("pass 'G1'", fees.Message, StringComparison.Ordinal);
        Assert.Equal(2, refusal.Count);

        Assert.NotNull(SemanticsGroupCHarness.Compile(TwoPasses(2, BothSummed)));
        Assert.NotNull(SemanticsGroupCHarness.Compile(TwoPasses(1)));
    }

    [Fact]
    public void B4_with_sum_declared_each_committing_pass_compares_both_sums_and_the_difference_breaks()
    {
        var committedByFirst = Both(version => TwoPasses(version, BothSummed), "Id,Sym,Qty,Fee\nL1,ABC,40,1.00\nL2,ABC,60,2.00", "Id,Sym,Qty,Fee\nR1,ABC,100,9.00");
        var committedBySecond = Both(version => TwoPasses(version, BothSummed), "Id,Sym,Qty,Fee\nL1,ABC,40,1.00\nL2,ABC,60,2.00", "Id,Sym,Qty,Fee\nR1,ABC,90,3.00");

        Assert.Equal("G1", committedByFirst.V2.Explanation.CommittedBy);
        Assert.Equal((FieldOutcome.Break, FieldOutcome.Break), (committedByFirst.V1.Outcome, committedByFirst.V2.Outcome));
        Assert.Equal("Fees:Break:None:NotEmpty:NotEmpty", Diffs(committedByFirst.V2));
        Assert.Equal("G2", committedBySecond.V2.Explanation.CommittedBy);
        Assert.Equal((FieldOutcome.Break, FieldOutcome.Break), (committedBySecond.V1.Outcome, committedBySecond.V2.Outcome));
        Assert.Equal("Quantity:Break:None:NotEmpty:NotEmpty", Diffs(committedBySecond.V2));
        Assert.Equal(string.Empty, LeftOut(committedBySecond.V2));
    }

    // T3 with a combined entry: a text the members disagree on still breaks when it shares no value with the other side, and
    // an undeclared decimal beside it is left out.
    [Fact]
    public void T3_text_readings_still_break_and_an_undeclared_decimal_beside_them_is_left_out()
    {
        string Profile(int version) => Document(
            version,
            [InstrumentField, Field("Quantity", "Decimal", "Economic", 0), "{ \"name\": \"Ref\", \"type\": \"Symbol\", \"role\": \"Economic\" }", Field("Fees", "Decimal", "Economic", 2)],
            Side([InstrumentRule, Symbol("Ref", "Ref")], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            Side([InstrumentRule, Symbol("Ref", "Ref")], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            "Id,Sym,Qty,Ref,Fee",
            GroupPath("[ \"Instrument\" ]", "[ \"Quantity\" ]", "\"Ref\": { \"combine\": \"same\" }, \"Fees\": { \"combine\": \"none\" }"));

        var (v1, v2) = Both(Profile, "Id,Sym,Qty,Ref,Fee\nL1,ABC,60,C3a,1.00\nL2,ABC,40,C3b,1.00", "Id,Sym,Qty,Ref,Fee\nR1,ABC,100,T3,9.00");

        Assert.Equal(FieldOutcome.Break, v1.Outcome);
        Assert.Equal("Fees:Break:None:NotEmpty:NotEmpty | Ref:Break:None:MembersDisagree:NotEmpty", Diffs(v1));
        Assert.Equal(FieldOutcome.Break, v2.Outcome);
        Assert.Equal("Ref:Break:None:MembersDisagree:NotEmpty", Diffs(v2));
        Assert.Equal("Fees", LeftOut(v2));
    }

    [Fact]
    public void A_pair_of_single_rows_leaves_nothing_out_and_the_coverage_adds_up()
    {
        string Pair(int version) => Document(
            version,
            [KeyField, Field("Fees", "Decimal", "Economic", 2)],
            Side([KeyRule], [Number("Fee", "Fees")]),
            Side([KeyRule], [Number("Fee", "Fees")]),
            "Id,Ref,Fee",
            PairPath());
        var single = Run(Pair(2), "Id,Ref,Fee\nL1,T1,5.00", "Id,Ref,Fee\nR1,T1,6.00");
        var combined = Run(WithFees(2), "Id,Sym,Qty,Fee\nL1,ABC,40,5.00\nL2,ABC,60,5.00", "Id,Sym,Qty,Fee\nR1,ABC,100,7.00");

        Assert.Equal(FieldOutcome.Break, Matched(single).Outcome);
        Assert.Equal(string.Empty, LeftOut(Matched(single)));
        var fees = Assert.Single(combined.Summary.Coverage(), row => string.Equals(row.Field, "Fees", StringComparison.Ordinal));
        Assert.Equal((1, 0, 1), (fees.Pairs, fees.Measured, fees.NotCombined));
        Assert.All(
            combined.Summary.Coverage().Concat(single.Summary.Coverage()),
            row => Assert.Equal(
                row.Pairs,
                row.PlainAgreements + row.BlankOnBoth + row.UnknownOnBoth + row.SkippedByCondition + row.NotCombined + row.Explained + row.WithinTolerance + row.Breaks + row.Unresolved));
    }

    [Fact]
    public void Version_1_never_leaves_a_field_out_for_want_of_a_way_to_combine()
    {
        var results = new[]
        {
            Run(WithFees(1), "Id,Sym,Qty,Fee\nL1,ABC,40,5.00\nL2,ABC,60,5.00", "Id,Sym,Qty,Fee\nR1,ABC,100,7.00"),
            Run(TwoPasses(1, BothSummed), "Id,Sym,Qty,Fee\nL1,ABC,40,1.00\nL2,ABC,60,2.00", "Id,Sym,Qty,Fee\nR1,ABC,90,3.00"),
        };

        Assert.All(results.SelectMany(result => result.Entries), entry => Assert.DoesNotContain(entry.Evidence, item => item.State is EvidenceState.NotCombined));
        Assert.All(results.SelectMany(result => result.Summary.Coverage()), row => Assert.Equal(0, row.NotCombined));
    }

    // C6b. The profile declares how a combined field is obtained. Two fills, 40 and 60, make one trade of 100.
    private static string Fills(int version, string diffFields) => Document(
        version,
        [InstrumentField, Field("Quantity", "Decimal", "Economic", 0), Field("Price", "Decimal", "Economic", 2)],
        Side([InstrumentRule], [Number("Qty", "Quantity"), Number("Px", "Price")]),
        Side([InstrumentRule], [Number("Qty", "Quantity"), Number("Px", "Price")]),
        "Id,Sym,Qty,Px",
        GroupPath("[ \"Instrument\" ]", "[ \"Quantity\" ]", diffFields));

    private const string FillHeader = "Id,Sym,Qty,Px\n";

    [Fact]
    public void A_price_declared_same_compares_two_fills_at_one_price_with_the_single_price()
    {
        var (v1, v2) = Both(
            version => Fills(version, "\"Price\": { \"combine\": \"same\" }"),
            FillHeader + "L1,ABC,40,0.72\nL2,ABC,60,0.72",
            FillHeader + "R1,ABC,100,0.72");

        Assert.Equal(FieldOutcome.Break, v1.Outcome);
        Assert.Equal("Price:Break:None:NotEmpty:NotEmpty", Diffs(v1));
        Assert.Equal(1.44m, Assert.Single(v1.Diffs).Left.Number);
        Assert.Equal(FieldOutcome.Exact, v2.Outcome);
        Assert.Empty(v2.Diffs);
        Assert.Equal(string.Empty, LeftOut(v2));
        Assert.Equal((3, 3), (v2.FieldsCompared, v2.FieldsMeasured));
    }

    [Fact]
    public void A_price_declared_none_is_left_out()
    {
        var (v1, v2) = Both(version => Fills(version, "\"Price\": { \"combine\": \"none\" }"), FillHeader + "L1,ABC,40,0.72\nL2,ABC,60,0.72", FillHeader + "R1,ABC,100,0.72");

        Assert.Equal(FieldOutcome.Break, v1.Outcome);
        Assert.Equal(FieldOutcome.Exact, v2.Outcome);
        Assert.Equal("Price", LeftOut(v2));
    }

    [Fact]
    public void A_price_declared_same_that_the_fills_disagree_on_is_unresolved()
    {
        var (v1, v2) = Both(
            version => Fills(version, "\"Price\": { \"combine\": \"same\" }"),
            FillHeader + "L1,ABC,40,0.72\nL2,ABC,60,0.73",
            FillHeader + "R1,ABC,100,0.72");

        Assert.Equal(FieldOutcome.Break, v1.Outcome);
        Assert.Equal(FieldOutcome.Unresolved, v2.Outcome);
        Assert.Equal("Price:Unresolved:EmptyValue:MembersDisagree:NotEmpty", Diffs(v2));
    }

    [Fact]
    public void A_field_declared_sum_compares_the_sums()
    {
        string Profile(int version) => Document(
            version,
            [InstrumentField, Field("Quantity", "Decimal", "Economic", 0), Field("Fees", "Decimal", "Economic", 2)],
            Side([InstrumentRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            Side([InstrumentRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            "Id,Sym,Qty,Fee",
            GroupPath("[ \"Instrument\" ]", "[ \"Quantity\" ]", "\"Fees\": { \"combine\": \"sum\" }"));

        var equal = Both(Profile, "Id,Sym,Qty,Fee\nL1,ABC,40,3.00\nL2,ABC,60,4.00", "Id,Sym,Qty,Fee\nR1,ABC,100,7.00");
        var differ = Both(Profile, "Id,Sym,Qty,Fee\nL1,ABC,40,5.00\nL2,ABC,60,5.00", "Id,Sym,Qty,Fee\nR1,ABC,100,7.00");
        var blank = Both(Profile, "Id,Sym,Qty,Fee\nL1,ABC,40,5.00\nL2,ABC,60,", "Id,Sym,Qty,Fee\nR1,ABC,100,7.00");

        Assert.Equal((FieldOutcome.Exact, FieldOutcome.Exact), (equal.V1.Outcome, equal.V2.Outcome));
        Assert.Equal(string.Empty, LeftOut(equal.V2));
        Assert.Equal((FieldOutcome.Break, FieldOutcome.Break), (differ.V1.Outcome, differ.V2.Outcome));
        Assert.Equal("Fees:Break:None:NotEmpty:NotEmpty", Diffs(differ.V2));
        Assert.Equal(FieldOutcome.Unresolved, blank.V2.Outcome);
        Assert.Equal("Fees:Unresolved:EmptyValue:IncompleteSum:NotEmpty", Diffs(blank.V2));
    }

    [Fact]
    public void An_entry_with_nothing_declared_and_nothing_compared_is_nothing_compared()
    {
        string Profile(int version) => Document(
            version,
            [InstrumentField, Field("Fees", "Decimal", "Economic", 2)],
            Side([InstrumentRule], [Number("Fee", "Fees")]),
            Side([InstrumentRule], [Number("Fee", "Fees")]),
            "Id,Sym,Fee",
            GroupPath("[ \"Instrument\" ]", "[ \"Fees\" ]"));

        var (v1, v2) = Both(Profile, "Id,Sym,Fee\nL1,ABC,2.00\nL2,ABC,3.00", "Id,Sym,Fee\nR1,ABC,5.00");

        Assert.Equal(FieldOutcome.Exact, v1.Outcome);
        Assert.Equal(FieldOutcome.Exact, v2.Outcome);
    }

    [Theory]
    [InlineData("\"Fees\": { \"combine\": \"total\" }", "UnknownCombine")]
    [InlineData("\"Currency\": { \"combine\": \"sum\" }", "CombineSumNeedsDecimal")]
    [InlineData("\"Quantity\": { \"combine\": \"same\" }", "CombineContradictsConserve")]
    public void A_combine_declaration_that_cannot_be_run_is_refused_in_version_2_and_ignored_in_version_1(string diffFields, string code)
    {
        string Profile(int version) => Document(
            version,
            [InstrumentField, Field("Quantity", "Decimal", "Economic", 0), Field("Fees", "Decimal", "Economic", 2), "{ \"name\": \"Currency\", \"type\": \"Symbol\", \"role\": \"Economic\" }"],
            Side([InstrumentRule, Symbol("Ccy", "Currency")], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            Side([InstrumentRule, Symbol("Ccy", "Currency")], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            "Id,Sym,Qty,Fee,Ccy",
            GroupPath("[ \"Instrument\" ]", "[ \"Quantity\" ]", diffFields));

        var refusal = SemanticsGroupCHarness.Refusal(Profile(2));
        Assert.Contains(refusal, error => error.Code == code);

        var v1 = SemanticsGroupCHarness.Compile(Profile(1));
        Assert.Contains(v1.Document.Diagnostics, diagnostic => diagnostic.Path.EndsWith(".combine", StringComparison.Ordinal));
    }

    [Fact]
    public void The_declaration_is_in_the_public_plan_the_hash_and_the_written_profile()
    {
        var declared = Fills(2, "\"Price\": { \"combine\": \"same\" }");
        var undeclared = Fills(2, "\"Price\": { \"combine\": \"none\" }");
        var compiled = SemanticsGroupCHarness.Compile(declared);

        var price = Assert.Single(compiled.Plan.Paths.Single().Compared, field => field.Field.Name == "Price");
        Assert.Equal("same", price.Combine);
        Assert.False(string.Equals(compiled.Hash, SemanticsGroupCHarness.Compile(undeclared).Hash, StringComparison.Ordinal));
        Assert.Equal(compiled.Hash, SemanticsGroupCHarness.Compile(Fills(2, "\"Price\": { \"combine\": \"same\" }")).Hash);

        var written = ProfileDocument.Parse(compiled.Document.ToJson()).ToJson();
        Assert.Equal(compiled.Document.ToJson(), written);
        Assert.Contains("\"combine\": \"same\"", written, StringComparison.Ordinal);
    }

// B2 with the way to combine declared: the sums are compared and they differ.
    [Fact]
    public void B2_with_sum_declared_the_two_decimals_are_compared_and_break()
    {
        string Profile(int version) => Group(
            version,
            [Field("Fees", "Decimal", "Economic", 2), Field("Price", "Decimal", "Economic", 4)],
            [Number("Fee", "Fees"), Number("Px", "Price")],
            "Id,Sym,Qty,Fee,Px",
            "\"Fees\": { \"combine\": \"sum\" }, \"Price\": { \"combine\": \"sum\" }");

        var (v1, v2) = Both(Profile, Header + "L1,ABC,40,1.00,9.0000\nL2,ABC,60,1.00,9.0000", Header + "R1,ABC,100,5.00,1.0000");

        Assert.Equal((FieldOutcome.Break, FieldOutcome.Break), (v1.Outcome, v2.Outcome));
        Assert.Equal("Fees:Break:None:NotEmpty:NotEmpty | Price:Break:None:NotEmpty:NotEmpty", Diffs(v2));
        Assert.Equal(string.Empty, LeftOut(v2));
    }

    [Fact]
    public void A_path_with_a_group_pass_refuses_a_compared_field_that_declares_nothing_and_names_the_pass()
    {
        var error = Assert.Single(SemanticsGroupCHarness.Refusal(Group(2, [Field("Fees", "Decimal", "Economic", 2)], [Number("Fee", "Fees")], "Id,Sym,Qty,Fee,Px", "")));

        Assert.Equal("MissingCombine", error.Code);
        Assert.Contains("Path 'all' compares 'Fees', but pass 'G1' commits entries that combine rows and neither conserves nor matches on it", error.Message, StringComparison.Ordinal);
        Assert.Contains("\"sum\"", error.Message, StringComparison.Ordinal);
        Assert.Contains("\"same\"", error.Message, StringComparison.Ordinal);
        Assert.Contains("\"none\"", error.Message, StringComparison.Ordinal);
        Assert.NotNull(SemanticsGroupCHarness.Compile(Group(1, [Field("Fees", "Decimal", "Economic", 2)], [Number("Fee", "Fees")], "Id,Sym,Qty,Fee,Px", "")));
    }

    [Fact]
    public void A_path_with_only_one_to_one_passes_needs_no_declaration()
    {
        string Pair(int version) => Document(
            version,
            [KeyField, Field("Fees", "Decimal", "Economic", 2), "{ \"name\": \"Ccy\", \"type\": \"Symbol\", \"role\": \"Economic\" }"],
            Side([KeyRule, Symbol("Ccy", "Ccy")], [Number("Fee", "Fees")]),
            Side([KeyRule, Symbol("Ccy", "Ccy")], [Number("Fee", "Fees")]),
            "Id,Ref,Fee,Ccy",
            PairPath());

        var v2 = Matched(Run(Pair(2), "Id,Ref,Fee,Ccy\nL1,T1,5.00,USD", "Id,Ref,Fee,Ccy\nR1,T1,6.00,USD"));

        Assert.Equal("Fees:Break:None:NotEmpty:NotEmpty", Diffs(v2));
    }

    [Fact]
    public void A_field_declared_none_still_compares_on_a_pair_of_single_rows_in_the_same_path()
    {
        string Profile(int version) => Document(
            version,
            [InstrumentField, Field("Quantity", "Decimal", "Economic", 0), Field("Fees", "Decimal", "Economic", 2)],
            Side([InstrumentRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            Side([InstrumentRule], [Number("Qty", "Quantity"), Number("Fee", "Fees")]),
            "Id,Sym,Qty,Fee",
            "{ \"id\": \"all\", \"route\": { \"rule\": \"route.all\" },\n"
            + "    \"passes\": [ { \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"Instrument\" ] },\n"
            + "                  { \"id\": \"G1\", \"pass\": \"match.groupSum\", \"block\": [ \"Instrument\" ], \"conserve\": [ \"Quantity\" ], \"many\": \"left\" } ],\n"
            + "    \"diff\": { \"fields\": { \"Fees\": { \"combine\": \"none\" } } } }");

        var single = Matched(Run(Profile(2), "Id,Sym,Qty,Fee\nL1,ABC,100,5.00", "Id,Sym,Qty,Fee\nR1,ABC,100,6.00"));

        Assert.Equal("Fees:Break:None:NotEmpty:NotEmpty", Diffs(single));
    }

    [Fact]
    public void None_beside_a_conserve_is_a_contradiction()
    {
        var refusal = SemanticsGroupCHarness.Refusal(Group(2, [], [], "Id,Sym,Qty,Fee,Px", "\"Quantity\": { \"combine\": \"none\" }"));

        Assert.Contains(refusal, error => error.Code == "CombineContradictsConserve" && error.Message.Contains("'none' contradicts it", StringComparison.Ordinal));
    }
}
