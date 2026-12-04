using static RecDiffy.Tests.Issue73TypedConditionTests;

namespace RecDiffy.Tests;

// Issue 73, typed operands. The message of OperandNotDecimal says what is wrong with the number and gives no digit count, because
// the decimal type holds some numbers of 29 digits and not others, so a count would be wrong for one of them. Every profile
// declares a culture.
public class Issue73OperandMessageTests
{
    private static string Profile(string clause) =>
        Issue73ReadContractTests.Profile(2, Columns, Fields, TradeSide(), Applicable(clause));

    [Theory]
    [InlineData("100.2500000000000000000000000001")]
    [InlineData("1e-30")]
    public void The_message_says_the_decimal_type_cannot_hold_the_number_exactly_and_gives_no_digit_count(string written)
    {
        var error = Assert.Single(Assert.Throws<ProfileCompileException>(() => ProfileDocument.Parse(Profile(When("Quantity", "\"equals\": " + written)))).Errors);

        Assert.Equal("OperandNotDecimal", error.Code);
        Assert.Contains("the decimal type cannot hold exactly", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("28", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("significant digits", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_number_of_29_digits_that_the_decimal_holds_exactly_is_accepted()
    {
        var parsed = ProfileDocument.Parse(Profile(When("Quantity", "\"equals\": 79228162514264337593543950335")));

        Assert.NotNull(Assert.Single(parsed.Paths).Diff!.Fields["Amount"].ApplicableWhen);
    }
}
