using System.Runtime.CompilerServices;
using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// B1. An empty value keeps the reason it is empty. Each test compiles and runs a small profile and reads the reason from
// the canonical value of the row.
public class SemanticsGroupB1Tests
{
    private const string Columns = "Id,Ref,Fee";

    private static string FeeProfile(string rules = "") =>
        Profile([KeyField, Field("Fees", "Decimal", "Economic", 2)], Side([KeyRule], [Number("Fee", "Fees")]), rules);

    private static EmptyReason ReasonOf(IReconciliationResult result, Side side, string field)
    {
        var entry = Assert.Single(result.Entries, found => found.Alignment == Alignment.Matched);
        return result.Projection(entry.Id, side)[field].Reason;
    }

    [Fact]
    public void A_blank_source_cell_is_blank_in_source()
    {
        var result = Run(FeeProfile(), Columns + "\nL1,T1,", Columns + "\nR1,T1,1.00");

        Assert.Equal(EmptyReason.BlankInSource, ReasonOf(result, Side.Left, "Fees"));
        Assert.Equal(EmptyReason.NotEmpty, ReasonOf(result, Side.Right, "Fees"));
    }

    [Fact]
    public void A_whitespace_source_cell_is_blank_in_source()
    {
        var result = Run(FeeProfile(), Columns + "\nL1,T1,   ", Columns + "\nR1,T1,1.00");

        Assert.Equal(EmptyReason.BlankInSource, ReasonOf(result, Side.Left, "Fees"));
    }

    [Fact]
    public void A_declared_field_no_rule_writes_is_never_written()
    {
        var profile = Profile([KeyField, Field("Fees", "Decimal", "Economic", 2)], Side([KeyRule], []), "");

        var result = Run(profile, Columns + "\nL1,T1,1.00", Columns + "\nR1,T1,1.00");

        Assert.Equal(EmptyReason.NeverWritten, ReasonOf(result, Side.Left, "Fees"));
        Assert.Equal(EmptyReason.NeverWritten, ReasonOf(result, Side.Right, "Fees"));
    }

    [Fact]
    public void A_value_a_rule_could_not_derive_is_erased_by_a_rule()
    {
        var derived = "{ \"identify\": [ " + string.Join(", ", KeyRule, Symbol("Side", "Side"), Symbol("Kind", "AssetClass")) + " ], \"parse\": [ "
            + string.Join(", ", Number("Qty", "Quantity"), Number("Px", "Price"), Number("Accrued", "Accrued"), Number("Net", "NetCash"))
            + " ], \"derive\": [ { \"rule\": \"fees.inferFromNet\", \"to\": \"Fees\" } ] }";
        var profile = Profile(TradeProfileFields, derived, "");
        var header = "Id,Ref,Side,Kind,Qty,Px,Accrued,Net";

        var result = Run(profile, header + "\nL1,T1,BUY,Bond,100,99.5,1.00,", header + "\nR1,T1,BUY,Bond,100,99.5,1.00,9951.00");

        Assert.Equal(EmptyReason.ErasedByRule, ReasonOf(result, Side.Left, "Fees"));
        Assert.Equal(EmptyReason.NotEmpty, ReasonOf(result, Side.Right, "Fees"));
    }

    [Fact]
    public void Text_a_parse_rule_cannot_read_is_unreadable_and_not_blank()
    {
        var result = Run(FeeProfile(), Columns + "\nL1,T1,abc", Columns + "\nR1,T1,1.00");

        var left = Assert.Single(result.Rows, row => row.Row.Source == "left").Row;
        Assert.Equal(EmptyReason.Unreadable, result.Canonical(left)["Fees"].Reason);
    }

    private const string Group = """
        {
          "formatVersion": 1, "profileId": "semantics-b1-group", "version": "1.0.0", "culture": "en-US",
          "sources": { "left": { "rowKey": "Id" }, "right": { "rowKey": "Id" } },
          "fields": [
            { "name": "Counterparty", "type": "Symbol", "role": "Key" },
            { "name": "Desk", "type": "Symbol", "role": "Identity" },
            { "name": "Quantity", "type": "Decimal", "scale": 2, "role": "Economic" },
            { "name": "NetCash", "type": "Decimal", "scale": 2, "role": "Economic" }
          ],
          "normalization": {
            "left": { "identify": [ { "rule": "symbol.map", "from": "Cpty", "to": "Counterparty" }, { "rule": "symbol.map", "from": "Desk", "to": "Desk" } ], "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" }, { "rule": "decimal.parse", "from": "Cash", "to": "NetCash" } ] },
            "right": { "identify": [ { "rule": "symbol.map", "from": "Cpty", "to": "Counterparty" }, { "rule": "symbol.map", "from": "Desk", "to": "Desk" } ], "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" }, { "rule": "decimal.parse", "from": "Cash", "to": "NetCash" } ] }
          },
          "paths": [ { "id": "p", "route": { "rule": "route.all" }, "passes": [ { "id": "P3", "pass": "match.groupSum", "many": "left", "block": ["Counterparty"], "conserve": ["Quantity"] } ] } ]
        }
        """;

    private const string GroupColumns = "Id,Cpty,Desk,Qty,Cash";

    private static IReconciliationResult RunGroup(string left, string right) => Run(Group, GroupColumns + "\n" + left, GroupColumns + "\n" + right);

    [Fact]
    public void Members_that_must_share_a_value_and_do_not_leave_it_empty_for_that_reason()
    {
        var result = RunGroup("L1,C1,D1,1,10\nL2,C1,D2,2,10", "R1,C1,D1,3,20");

        Assert.Equal(EmptyReason.MembersDisagree, ReasonOf(result, Side.Left, "Desk"));
        Assert.Equal(EmptyReason.NotEmpty, ReasonOf(result, Side.Right, "Desk"));
    }

    [Fact]
    public void A_sum_over_members_one_of_which_is_empty_is_an_incomplete_sum()
    {
        var result = RunGroup("L1,C1,D1,1,10\nL2,C1,D1,2,", "R1,C1,D1,3,10");

        Assert.Equal(EmptyReason.IncompleteSum, ReasonOf(result, Side.Left, "NetCash"));
        Assert.Equal(EmptyReason.NotEmpty, ReasonOf(result, Side.Right, "NetCash"));
    }

    [Fact]
    public void A_sum_past_the_decimal_range_is_an_overflow()
    {
        const string Max = "79228162514264337593543950335";

        var result = RunGroup($"L1,C1,D1,1,{Max}\nL2,C1,D1,2,{Max}", "R1,C1,D1,3,10");

        Assert.Equal(EmptyReason.Overflow, ReasonOf(result, Side.Left, "NetCash"));
    }

    [Fact]
    public void A_cell_and_a_result_value_stay_the_size_they_were()
    {
        Assert.Equal(48, Unsafe.SizeOf<CanonicalCell>());
        Assert.Equal(48, Unsafe.SizeOf<CanonicalValue>());
    }

    [Fact]
    public void Equality_hashing_and_comparison_ignore_the_reason()
    {
        var blank = CanonicalCell.Null(FieldType.Decimal, EmptyReason.BlankInSource);
        var erased = CanonicalCell.Null(FieldType.Decimal, EmptyReason.ErasedByRule);
        var unclassified = CanonicalCell.Null(FieldType.Decimal);

        Assert.Equal(blank, erased);
        Assert.Equal(blank, unclassified);
        Assert.True(blank == erased);
        Assert.False(blank != erased);
        Assert.Equal(blank.GetHashCode(), erased.GetHashCode());
        Assert.NotEqual(blank, CanonicalCell.Null(FieldType.Date, EmptyReason.BlankInSource));
        Assert.NotEqual(blank, CanonicalCell.FromDecimal(0m));
        Assert.Single(new HashSet<CanonicalCell> { blank, erased, unclassified });

        var valueBlank = new CanonicalValue(FieldType.Text, true, 0m, default, 0) { Reason = EmptyReason.BlankInSource };
        var valueUnknown = new CanonicalValue(FieldType.Text, true, 0m, default, 0) { Reason = EmptyReason.MembersDisagree };
        Assert.Equal(valueBlank, valueUnknown);
        Assert.Equal(valueBlank.GetHashCode(), valueUnknown.GetHashCode());
    }

    [Fact]
    public void A_reason_that_differs_does_not_change_a_result_the_row_is_compared_in()
    {
        var blankBoth = Run(FeeProfile(), Columns + "\nL1,T1,", Columns + "\nR1,T1,");
        var neverWrittenLeft = Run(Profile([KeyField, Field("Fees", "Decimal", "Economic", 2)], Side([KeyRule], []), ""), Columns + "\nL1,T1,", Columns + "\nR1,T1,");

        Assert.Equal(FieldOutcome.Exact, Assert.Single(blankBoth.Entries).Outcome);
        Assert.Equal(FieldOutcome.Exact, Assert.Single(neverWrittenLeft.Entries).Outcome);
    }
}
