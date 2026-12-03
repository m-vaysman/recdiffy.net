using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// A7. A blank subject does not grant a tolerance: a tolerance's when with notEquals fails when its field holds nothing.
public class SemanticsGroupA7Tests
{
    private const string Columns = "Id,Ref,Kind,Amount";

    private static string[] Fields =>
    [
        KeyField,
        "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
        Field("Amount", "Decimal", "Economic", 2),
    ];

    private static string Mapping => Side([KeyRule, Symbol("Kind", "AssetClass")], [Number("Amount", "Amount")]);

    private static string ToleranceExcluding(string field) =>
        "\"Amount\": { \"tolerance\": { \"absolute\": 1000, \"when\": { \"field\": \"" + field + "\", \"notEquals\": \"Swap\" } } }";

    // D8. The field in the tolerance's when is misspelled, so it holds nothing on either row.
    [Fact]
    public void A_tolerance_that_excludes_swaps_does_not_apply_when_its_field_holds_nothing()
    {
        var result = Run(
            Profile(Fields, Mapping, ToleranceExcluding("AsetClass")),
            Columns + "\nL1,T1,Swap,1.00",
            Columns + "\nR1,T1,Swap,999.00");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "Amount"));
    }

    // The same profile with a declared field that no rule fills.
    [Fact]
    public void A_tolerance_that_excludes_swaps_does_not_apply_when_a_declared_field_is_never_filled()
    {
        string[] fields = [.. Fields, "{ \"name\": \"Book\", \"type\": \"Symbol\", \"role\": \"Identity\" }"];

        var result = Run(
            Profile(fields, Mapping, ToleranceExcluding("Book")),
            Columns + "\nL1,T1,Swap,1.00",
            Columns + "\nR1,T1,Swap,999.00");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "Amount"));
    }

    [Fact]
    public void A_tolerance_that_excludes_swaps_still_applies_to_a_row_that_is_not_a_swap()
    {
        var result = Run(
            Profile(Fields, Mapping, ToleranceExcluding("AssetClass")),
            Columns + "\nL1,T1,Bond,1.00",
            Columns + "\nR1,T1,Bond,999.00");

        Assert.Equal(FieldOutcome.WithinTolerance, OutcomeOf(result, "Amount"));
    }

    [Fact]
    public void A_tolerance_that_excludes_swaps_does_not_apply_to_a_swap()
    {
        var result = Run(
            Profile(Fields, Mapping, ToleranceExcluding("AssetClass")),
            Columns + "\nL1,T1,Swap,1.00",
            Columns + "\nR1,T1,Swap,999.00");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "Amount"));
    }

    // The applicableWhen condition is not part of this fix: a missing field still passes its notEquals.
    [Fact]
    public void An_applicableWhen_with_notEquals_on_a_field_that_holds_nothing_still_compares_the_field()
    {
        var result = Run(
            Profile(Fields, Mapping, "\"Amount\": { \"applicableWhen\": { \"field\": \"AsetClass\", \"notEquals\": \"Swap\" } }"),
            Columns + "\nL1,T1,Swap,1.00",
            Columns + "\nR1,T1,Swap,999.00");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "Amount"));
    }
}
