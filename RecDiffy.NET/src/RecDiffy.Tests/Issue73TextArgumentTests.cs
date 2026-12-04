using RecDiffy.Results;
using static RecDiffy.Tests.Issue73ReadContractTests;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, a rule argument that the rule reads as text. A Decimal field keeps its parsed scale in its display text ("1" is
// not "1.00"), and a Date field its format, so equal values read as different text. A profile of format version 2 refuses such
// an argument at compile when it names a Decimal or a Date field. A source column is raw text and stays allowed, and so does a
// Text, Symbol or Identifier field. Format version 1 compiles the same text and runs it as it always did. Every profile declares
// a culture.
public class Issue73TextArgumentTests
{
    private const string Code = "TextArgumentOnTypedField";

    private static readonly string[] Columns = ["Id", "Ref", "Flag", "Qty", "Dt", "Net", "Lei", "Name"];

    private static readonly string[] Fields =
    [
        KeyField,
        Field("Num", "Decimal", "Identity", 2),
        Field("Day", "Date", "Identity"),
        Field("Txt", "Symbol", "Identity"),
        Field("Quantity", "Decimal", "Economic", 0),
        Field("Price", "Decimal", "Identity", 6),
        Field("NetCash", "Decimal", "Economic", 2),
        Field("AssetClass", "Symbol", "Identity"),
        Field("Side", "Symbol", "Identity"),
        Field("Counterparty", "Identifier", "Identity"),
    ];

    private const string DateParse = "{ \"rule\": \"date.parse\", \"from\": \"Dt\", \"to\": \"Day\", \"formats\": [ \"yyyy-MM-dd\" ] }";

    private static readonly string[] Parse = [Number("Flag", "Num"), DateParse, Number("Qty", "Quantity"), Number("Net", "NetCash")];

    private static readonly string[] WithoutTypedWriters = [Number("Qty", "Quantity"), Number("Net", "NetCash")];

    private static string Text(int version, string[] identify, string[] parse, string[] derive, string[]? fields = null, string[]? columns = null) =>
        Profile(version, columns ?? Columns, fields ?? Fields, SideText(identify, parse, derive, []));

    private static string[] Identify => [KeyRule, Symbol("Flag", "AssetClass"), Symbol("Flag", "Txt")];

    private static IReadOnlyList<ProfileError> Refused(string json) => SemanticsGroupCHarness.Refusal(json);

    // The same profile as format version 1 compiles, and as format version 2 it is refused once for each side.
    private static void RefusedOnEachSide(string rule, string argument, string field, string type, string[] identify, string[] parse, string[] derive)
    {
        var errors = Refused(Text(2, identify, parse, derive)).Where(error => error.Code == Code).ToArray();

        Assert.Equal(2, errors.Length);
        Assert.All(errors, error =>
        {
            Assert.Contains(rule, error.Message, StringComparison.Ordinal);
            Assert.Contains("'" + argument + "'", error.Message, StringComparison.Ordinal);
            Assert.Contains("'" + field + "'", error.Message, StringComparison.Ordinal);
            Assert.Contains(type, error.Message, StringComparison.Ordinal);
            Assert.Contains("source column", error.Message, StringComparison.Ordinal);
        });
        Assert.Contains(errors, error => error.Message.Contains("left", StringComparison.Ordinal));
        Assert.Contains(errors, error => error.Message.Contains("right", StringComparison.Ordinal));
        Assert.Equal(1, Compile(Text(1, identify, parse, derive)).FormatVersion);
    }

    [Fact]
    public void A_perspective_that_names_a_decimal_field_is_refused_for_cash_to_perspective()
    {
        string[] derive = [Call("cash.toPerspective", "\"to\": \"NetCash\", \"perspective\": \"Num\", \"invertWhen\": \"1\"")];

        RefusedOnEachSide("cash.toPerspective", "perspective", "Num", "Decimal", Identify, Parse, derive);
    }

    [Fact]
    public void A_perspective_that_names_a_date_field_is_refused_for_cash_to_perspective()
    {
        string[] derive = [Call("cash.toPerspective", "\"to\": \"NetCash\", \"perspective\": \"Day\", \"invertWhen\": \"2025-01-02\"")];

        RefusedOnEachSide("cash.toPerspective", "perspective", "Day", "Date", Identify, Parse, derive);
    }

    [Fact]
    public void A_code_that_names_a_decimal_field_is_refused_for_side_resolve()
    {
        string[] derive = [Call("side.resolve", "\"code\": \"Num\", \"quantity\": \"Qty\"")];

        RefusedOnEachSide("side.resolve", "code", "Num", "Decimal", Identify, Parse, derive);
    }

    [Fact]
    public void A_perspective_that_names_a_date_field_is_refused_for_side_resolve()
    {
        string[] derive = [Call("side.resolve", "\"code\": \"Flag\", \"quantity\": \"Qty\", \"invertWhen\": \"x\", \"perspective\": \"Day\"")];

        RefusedOnEachSide("side.resolve", "perspective", "Day", "Date", Identify, Parse, derive);
    }

    [Fact]
    public void An_asset_that_names_a_decimal_field_is_refused_for_side_resolve()
    {
        string[] derive = [Call("side.resolve", "\"code\": \"Flag\", \"quantity\": \"Qty\", \"asset\": \"Num\"")];

        RefusedOnEachSide("side.resolve", "asset", "Num", "Decimal", Identify, Parse, derive);
    }

    [Fact]
    public void A_from_that_names_a_decimal_field_is_refused_for_party_resolve_lei()
    {
        string[] identify = [KeyRule, Symbol("Flag", "Num"), Call("party.resolveLei", "\"from\": \"Num\", \"to\": \"Counterparty\"")];

        RefusedOnEachSide("party.resolveLei", "from", "Num", "Decimal", identify, WithoutTypedWriters, []);
    }

    [Fact]
    public void A_from_that_names_a_date_field_is_refused_for_party_resolve_alias()
    {
        string[] identify = [KeyRule, Symbol("Flag", "Day"), Call("party.resolveAlias", "\"from\": \"Day\", \"to\": \"Counterparty\"")];

        RefusedOnEachSide("party.resolveAlias", "from", "Day", "Date", identify, WithoutTypedWriters, []);
    }

    [Fact]
    public void A_format_by_that_names_a_decimal_field_is_refused_for_date_parse()
    {
        string[] parse = [Number("Flag", "Num"), "{ \"rule\": \"date.parse\", \"from\": \"Dt\", \"to\": \"Day\", \"formats\": [ \"yyyy-MM-dd\" ], \"formatBy\": \"Num\" }"];

        RefusedOnEachSide("date.parse", "formatBy", "Num", "Decimal", Identify, parse, []);
    }

    [Fact]
    public void A_from_that_names_a_decimal_field_is_refused_for_price_from_32nds()
    {
        string[] parse = [Number("Flag", "Num"), Call("price.from32nds", "\"from\": \"Num\", \"to\": \"Price\"")];

        RefusedOnEachSide("price.from32nds", "from", "Num", "Decimal", Identify, parse, []);
    }

    [Fact]
    public void A_number_argument_that_names_a_decimal_field_is_not_refused()
    {
        string[] derive = [Call("quantity.absolute", "\"from\": \"Num\", \"to\": \"Quantity\"")];

        var compiled = Compile(Text(2, Identify, [Number("Flag", "Num"), Number("Net", "NetCash")], derive));

        Assert.Equal(2, compiled.FormatVersion);
    }

    [Fact]
    public void A_name_that_is_a_listed_column_and_a_decimal_field_is_the_column_and_compiles()
    {
        string[] fields = [.. Fields, Field("Flag", "Decimal", "Identity", 2)];
        string[] derive = [Call("cash.toPerspective", "\"to\": \"NetCash\", \"perspective\": \"Flag\", \"invertWhen\": \"1\"")];

        var compiled = Compile(Text(2, Identify, Parse, derive, fields));

        var read = Assert.Single(Reads(compiled, Side.Left, "cash.toPerspective").Reads!.Value, read => read.Argument == "perspective");
        Assert.Equal(ReadSource.Column, read.Read.Source);
    }

    [Fact]
    public void A_perspective_that_names_a_text_field_compiles_and_is_read_as_the_text_it_holds()
    {
        string[] derive = [Call("cash.toPerspective", "\"to\": \"NetCash\", \"perspective\": \"Txt\", \"invertWhen\": \"1\"")];
        var profile = Text(2, Identify, Parse, derive);
        const string header = "Id,Ref,Flag,Qty,Dt,Net,Lei,Name\n";

        var same = Run(profile, header + "L1,T1,1,10,2025-01-02,100.00,,", header + "R1,T1,1,10,2025-01-02,100.00,,");
        var different = Run(profile, header + "L1,T1,1,10,2025-01-02,100.00,,", header + "R1,T1,2,10,2025-01-02,100.00,,");

        Assert.Equal(["Matched/Exact"], same.Entries.Select(entry => entry.Alignment + "/" + entry.Outcome), StringComparer.Ordinal);
        Assert.Equal(FieldOutcome.Break, OutcomeOf(different, "NetCash"));
    }

    // E10 of the second review. The perspective is a Decimal field. Left holds 1 and right holds 1.00 and both are the perspective
    // 1, so both sides invert and 100 against -100 breaks. Read as text the left inverts and the right does not, and the pair is Exact.
    [Fact]
    public void Format_version_1_still_reads_a_decimal_field_as_its_display_text_and_gives_the_base_result()
    {
        string[] derive = [Call("cash.toPerspective", "\"to\": \"NetCash\", \"perspective\": \"Num\", \"invertWhen\": \"1\"")];
        var profile = Text(1, Identify, Parse, derive);
        const string header = "Id,Ref,Flag,Qty,Dt,Net,Lei,Name\n";

        var result = Run(profile, header + "L1,T1,1,10,2025-01-02,100.00,,", header + "R1,T1,1.00,10,2025-01-02,-100.00,,");

        Assert.Equal(["Matched/Exact"], result.Entries.Select(entry => entry.Alignment + "/" + entry.Outcome), StringComparer.Ordinal);
    }
}
