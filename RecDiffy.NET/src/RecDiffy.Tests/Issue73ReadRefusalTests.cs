using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, the read contract. A format version 2 profile refuses a condition or a rule argument whose name stands for
// nothing, at compile and with a named error. Where the compiler already refused, the code is the one it had, and it is
// given once. The same text as format version 1 compiles, as it always did.
public class Issue73ReadRefusalTests
{
    private static readonly string[] Fields =
    [
        KeyField,
        "{ \"name\": \"AssetClass\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
        "{ \"name\": \"Side\", \"type\": \"Symbol\", \"role\": \"Identity\" }",
        Field("Signed", "Decimal", "Economic", 0),
        Field("Quantity", "Decimal", "Economic", 0),
        Field("Amount", "Decimal", "Economic", 2),
    ];

    private static readonly string[] Columns = ["Id", "Ref", "Kind", "Code", "Qty", "Amt"];

    private static readonly string[] Identify = [KeyRule, Symbol("Kind", "AssetClass")];

    private static readonly string[] Parse = [Number("Qty", "Signed"), Number("Qty", "Quantity"), Number("Amt", "Amount")];

    private static string With(int version, string[]? parse = null, string[]? derive = null, string diff = "") =>
        Profile(version, Columns, Fields, SideText(Identify, parse ?? Parse, derive ?? [], []), diff);

    private static IReadOnlyList<ProfileError> Refusal(string json) => SemanticsGroupCHarness.Refusal(json);

    // One refusal for each side, because both sides are written the same way. A side of a format version 1 profile that
    // lists its columns already refused a name that is neither a field nor a listed column, and it refuses nothing more.
    private static void RefusedOnEachSide(string code, string fragment, bool alsoInFormat1, string[]? parse = null, string[]? derive = null, string diff = "")
    {
        var errors = Refusal(With(2, parse, derive, diff));

        Assert.Equal([code, code], errors.Select(error => error.Code), StringComparer.Ordinal);
        Assert.All(errors, error => Assert.Contains(fragment, error.Message, StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Message.Contains("left", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Message.Contains("right", StringComparison.Ordinal));
        if (alsoInFormat1)
            Assert.Equal([code, code], Refusal(With(1, parse, derive, diff)).Select(error => error.Code), StringComparer.Ordinal);
        else
            Assert.Equal(1, Compile(With(1, parse, derive, diff)).FormatVersion);
    }

    [Fact]
    public void A_condition_on_a_name_that_is_neither_a_field_nor_a_listed_column_is_refused()
    {
        string[] parse = [Number("Qty", "Signed"), Number("Qty", "Quantity"), Call("decimal.parse", "\"from\": \"Amt\", \"to\": \"Amount\"", Equal("Nowhere", "x"))];

        RefusedOnEachSide("UnknownColumn", "parse[2].when.field names 'Nowhere'", alsoInFormat1: true, parse);
    }

    [Fact]
    public void A_condition_on_a_compared_field_that_names_neither_is_refused_once()
    {
        var error = Assert.Single(Refusal(With(2, diff: "\"Amount\": { \"applicableWhen\": " + Equal("Nowhere", "x") + " }")));

        Assert.Equal("UnknownColumn", error.Code);
        Assert.Contains("'Nowhere'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_column_argument_that_names_only_a_declared_field_is_refused()
    {
        string[] parse = [Number("Qty", "Signed"), Number("Signed", "Quantity"), Number("Amt", "Amount")];

        RefusedOnEachSide("UnknownColumn", "parse[1].from: decimal.parse reads 'Signed' from the source", alsoInFormat1: false, parse);
    }

    [Fact]
    public void A_column_argument_that_names_neither_is_refused_once_for_each_side()
    {
        string[] parse = [Number("Qty", "Signed"), Number("Nowhere", "Quantity"), Number("Amt", "Amount")];

        RefusedOnEachSide("UnknownColumn", "parse[1].from names 'Nowhere'", alsoInFormat1: true, parse);
    }

    [Fact]
    public void An_argument_that_may_be_either_and_names_a_field_no_earlier_rule_writes_is_refused()
    {
        string[] parse = [Number("Qty", "Signed"), Call("price.from32nds", "\"from\": \"Quantity\", \"to\": \"Amount\"")];
        string[] derive = [Call("quantity.absolute", "\"from\": \"Signed\", \"to\": \"Quantity\"")];

        RefusedOnEachSide("FieldReadBeforeWrite", "parse[1].from: price.from32nds reads 'Quantity'", alsoInFormat1: false, parse, derive);
    }

    [Fact]
    public void An_argument_that_may_be_either_and_names_neither_is_refused_once_for_each_side()
    {
        string[] derive = [Call("side.resolve", "\"code\": \"Nowhere\", \"quantity\": \"Qty\"")];

        RefusedOnEachSide("UnknownColumn", "derive[0].code names 'Nowhere'", alsoInFormat1: true, derive: derive);
    }

    [Fact]
    public void A_default_name_that_is_neither_a_field_nor_a_listed_column_is_refused()
    {
        string[] derive = [Call("side.resolve", "\"code\": \"Code\", \"quantity\": \"Qty\", \"invertWhen\": \"Client\"")];

        RefusedOnEachSide("UnknownColumn", "derive[0].perspective names 'Reporting_Perspective'", alsoInFormat1: false, derive: derive);
    }

    [Fact]
    public void A_default_name_the_rule_does_not_read_is_not_refused()
    {
        string[] derive = [Call("side.resolve", "\"code\": \"Code\", \"quantity\": \"Qty\"")];

        var compiled = Compile(With(2, derive: derive));

        Assert.DoesNotContain(Reads(compiled, Side.Left, "side.resolve").Reads!.Value, read => read.Argument == "perspective");
    }
}
