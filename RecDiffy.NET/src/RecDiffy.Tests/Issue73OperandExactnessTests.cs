using System.Globalization;
using static RecDiffy.Tests.Issue73TypedConditionTests;

namespace RecDiffy.Tests;

// Issue 73, typed operands. A number operand of a format version 2 profile is held as a decimal, and a decimal holds at most 28
// significant digits. A number the profile wrote that the decimal cannot hold exactly is refused with a named error, and it is
// checked against the text the file wrote, because the JSON reader rounds the digits it cannot keep and says nothing.
public class Issue73OperandExactnessTests
{
    private static string Profile(string clause) =>
        Issue73ReadContractTests.Profile(2, Columns, Fields, TradeSide(), Applicable(clause));

    private static ProfileError Refused(string clause) =>
        Assert.Single(Assert.Throws<ProfileCompileException>(() => ProfileDocument.Parse(Profile(clause))).Errors);

    private static WhenClause Read(string clause) =>
        Assert.Single(ProfileDocument.Parse(Profile(clause)).Paths).Diff!.Fields["Amount"].ApplicableWhen!;

    [Theory]
    [InlineData("100.2500000000000000000000000001")]
    [InlineData("100.25000000000000000000000000000000001")]
    [InlineData("1e-30")]
    [InlineData("-1e-30")]
    [InlineData("100.2549999999999999999999999999999")]
    [InlineData("12345678901234567890123456789012345")]
    [InlineData("0.00000000000000000000000000001")]
    public void A_number_the_decimal_cannot_hold_exactly_is_refused_in_a_condition(string written)
    {
        var error = Refused(When("Quantity", "\"equals\": " + written));

        Assert.Equal("OperandNotDecimal", error.Code);
        Assert.Contains("paths[0].diff.fields.Amount.applicableWhen.equals", error.Message, StringComparison.Ordinal);
        Assert.Contains(written, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_number_the_decimal_cannot_hold_exactly_is_refused_in_not_equals_and_in_lists()
    {
        Assert.Equal("OperandNotDecimal", Refused(When("Quantity", "\"notEquals\": 100.2500000000000000000000000001")).Code);
        Assert.Equal("OperandNotDecimal", Refused(When("Quantity", "\"in\": [ 1, 1e-30 ]")).Code);
    }

    [Fact]
    public void A_number_the_decimal_cannot_hold_exactly_is_refused_in_a_route()
    {
        var json = Issue73ReadContractTests.Profile(
            2, Columns, Columns, Fields, TradeSide(), TradeSide(), RoutedPath("\"equals\": 100.2500000000000000000000000001", ""));

        Assert.Equal("OperandNotDecimal", Assert.Single(Assert.Throws<ProfileCompileException>(() => ProfileDocument.Parse(json)).Errors).Code);
    }

    [Theory]
    [InlineData("100.250", "100.25")]
    [InlineData("1.0025e2", "100.25")]
    [InlineData("100.25", "100.25")]
    [InlineData("10025e-2", "100.25")]
    [InlineData("-100.250", "-100.25")]
    [InlineData("0", "0")]
    [InlineData("-0.000", "0")]
    [InlineData("0e-30", "0")]
    [InlineData("0e400", "0")]
    [InlineData("1e0", "1")]
    [InlineData("1000e-3", "1")]
    [InlineData("79228162514264337593543950335", "79228162514264337593543950335")]
    [InlineData("0.0000000000000000000000000001", "0.0000000000000000000000000001")]
    [InlineData("100.2500000000000000000000000000", "100.25")]
    public void A_number_the_decimal_holds_exactly_is_accepted_whatever_its_spelling(string written, string text)
    {
        var clause = Read(When("Quantity", "\"equals\": " + written));

        Assert.Equal(decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture), clause.Numbers!.EqualsValue);
    }
}
