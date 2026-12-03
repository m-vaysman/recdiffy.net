using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCHarness;

namespace RecDiffy.Tests;

// Group C2: a compared number states its scale. Version 1 reads a missing scale as 0, so D1's 1.2 and 1.4 both become 1
// and compare Exact. Version 2 refuses a compared Decimal that has no scale member, at the field's path.
public class SemanticsGroupC2Tests
{
    private static readonly string[] RateColumns = ["Id", "Ref", "Rate"];

    private static string RateProfile(int version, string rate) =>
        Build(
            version,
            fields: string.Join(", ", KeyField, rate),
            parse: [Number("Rate", "Rate")],
            columns: RateColumns);

    [Fact]
    public void D1_a_compared_number_with_no_scale_is_refused_in_version_two()
    {
        var error = Only(RateProfile(2, "{ \"name\": \"Rate\", \"type\": \"Decimal\", \"role\": \"Economic\" }"));

        Assert.Equal("MissingScale", error.Code);
        Assert.Equal(
            "fields[1].scale: Economic field 'Rate' is a Decimal that is compared and declares no scale. Write \"scale\": N. Version 2 does not read a missing scale as 0.",
            error.Message);
    }

    [Fact]
    public void D1_in_version_one_the_same_profile_compiles_and_rounds_both_values_to_a_whole_number()
    {
        var result = Run(RateProfile(1, "{ \"name\": \"Rate\", \"type\": \"Decimal\", \"role\": \"Economic\" }"), "Id,Ref,Rate\nL1,T1,1.2", "Id,Ref,Rate\nR1,T1,1.4");

        Assert.Equal(1, Compile(RateProfile(1, "{ \"name\": \"Rate\", \"type\": \"Decimal\", \"role\": \"Economic\" }")).FormatVersion);
        Assert.Equal(Results.FieldOutcome.Exact, OutcomeOf(result, "Rate") ?? Results.FieldOutcome.Exact);
        Assert.Contains("Exact", Describe(result), StringComparison.Ordinal);
    }

    [Fact]
    public void A_scale_that_is_written_is_accepted_in_version_two_even_when_it_is_zero()
    {
        var kept = RateProfile(2, Field("Rate", "Decimal", "Economic", 4));
        var whole = RateProfile(2, Field("Rate", "Decimal", "Economic", 0));

        Assert.Equal(2, Compile(kept).FormatVersion);
        Assert.Equal(2, Compile(whole).FormatVersion);
        Assert.Contains("Exact", Describe(Run(whole, "Id,Ref,Rate\nL1,T1,1.2", "Id,Ref,Rate\nR1,T1,1.4")), StringComparison.Ordinal);
        Assert.DoesNotContain("Exact", Describe(Run(kept, "Id,Ref,Rate\nL1,T1,1.2", "Id,Ref,Rate\nR1,T1,1.4")), StringComparison.Ordinal);
    }

    [Fact]
    public void A_key_number_with_no_scale_is_refused_in_version_two()
    {
        var text = Build(
            2,
            fields: string.Join(", ", "{ \"name\": \"TradeId\", \"type\": \"Decimal\", \"role\": \"Key\" }", Field("Amount", "Decimal", "Economic", 2)),
            identify: [],
            parse: [Number("Ref", "TradeId"), Number("Amt", "Amount")]);

        Assert.Equal("fields[0].scale", Only(text).Message[..15]);
    }

    [Fact]
    public void A_number_that_is_not_compared_needs_no_scale()
    {
        var text = Build(2, fields: string.Join(", ", KeyField, Field("Amount", "Decimal", "Economic", 2), "{ \"name\": \"Memo\", \"type\": \"Decimal\", \"role\": \"Identity\" }"));

        Assert.Equal(2, Compile(text).FormatVersion);
    }

    [Fact]
    public void A_number_conserved_by_a_group_pass_needs_a_scale_even_when_it_is_not_compared()
    {
        string Text(int version) => Build(
            version,
            fields: string.Join(", ", Field("Instrument", "Symbol", "Key"), "{ \"name\": \"Quantity\", \"type\": \"Decimal\", \"role\": \"Identity\" }"),
            identify: [Symbol("Ref", "Instrument")],
            parse: [Number("Amt", "Quantity")],
            passes: "{ \"id\": \"G\", \"pass\": \"match.groupSum\", \"block\": [ \"Instrument\" ], \"conserve\": [ \"Quantity\" ], \"many\": \"left\" }");

        var error = Only(Text(2));

        Assert.Equal("MissingScale", error.Code);
        Assert.Equal(
            "fields[1].scale: Identity field 'Quantity' is a Decimal that is conserved by a group pass and declares no scale. Write \"scale\": N. Version 2 does not read a missing scale as 0.",
            error.Message);
        Assert.Equal(1, Compile(Text(1)).FormatVersion);
    }

    [Fact]
    public void Every_compared_number_without_a_scale_is_listed_in_field_order()
    {
        var text = Build(
            2,
            fields: string.Join(", ", KeyField, "{ \"name\": \"Amount\", \"type\": \"Decimal\", \"role\": \"Economic\" }", "{ \"name\": \"Fee\", \"type\": \"Decimal\", \"role\": \"Economic\" }"),
            parse: [Number("Amt", "Amount"), Number("Amt", "Fee")]);

        Assert.Equal(["fields[1].scale", "fields[2].scale"], Refusal(text).Select(error => error.Message[..15]), StringComparer.Ordinal);
    }
}
