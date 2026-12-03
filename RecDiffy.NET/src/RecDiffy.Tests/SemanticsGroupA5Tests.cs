using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// A5. A cell is read as the kind it was written: text written into a Decimal field is a Break, not an empty comparison.
public class SemanticsGroupA5Tests
{
    private static string CopyProfile() => Profile(
        [KeyField, Field("Notional", "Decimal", "Economic", 2)],
        Side([KeyRule, "{ \"rule\": \"text.copy\", \"from\": \"Notional\", \"to\": \"Notional\" }"], []),
        "");

    // C1. The files hold 100.00 and 250.00. The text rule writes a text cell into the Decimal field.
    [Fact]
    public void Text_written_into_a_decimal_field_is_a_break()
    {
        var result = Run(CopyProfile(), "Id,Ref,Notional\nL1,T1,100.00", "Id,Ref,Notional\nR1,T1,250.00");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "Notional"));
    }

    [Fact]
    public void Equal_text_written_into_a_decimal_field_is_still_a_break()
    {
        var result = Run(CopyProfile(), "Id,Ref,Notional\nL1,T1,100.00", "Id,Ref,Notional\nR1,T1,100.00");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(result, "Notional"));
    }

    // The control: a decimal parsed into a Decimal field compares as before.
    [Fact]
    public void A_decimal_read_into_a_decimal_field_is_compared_by_value()
    {
        var profile = Profile(
            [KeyField, Field("Notional", "Decimal", "Economic", 2)],
            Side([KeyRule], [Number("Notional", "Notional")]),
            "");

        var different = Run(profile, "Id,Ref,Notional\nL1,T1,100.00", "Id,Ref,Notional\nR1,T1,250.00");
        var same = Run(profile, "Id,Ref,Notional\nL1,T1,100.00", "Id,Ref,Notional\nR1,T1,100.00");

        Assert.Equal(FieldOutcome.Break, OutcomeOf(different, "Notional"));
        Assert.Null(OutcomeOf(same, "Notional"));
    }
}
