using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// A condition or a rule parameter can name a raw source column. The profile does not list its columns, so a typo read as
// an empty cell at run time. A side that declares sources.<side>.columns makes a name that is neither a declared field nor
// listed a compile error. A side that declares none is checked as before.
//
// The templates keep "formatVersion" out of their text and fill it in at run time. The profile corpus parses every raw
// string that holds that word as a whole profile, and these have @PLACEHOLDERS@ in them, so they are not valid JSON as written.
public class SemanticsGroupA8CompileColumnsTests
{
    private const string Template = """
        {
          "@FV@": 1,
          "profileId": "declared-columns",
          "version": "1.0.0",
          "culture": "",
          "sources": {
            "left": { "rowKey": "Id"@LEFT@ },
            "right": { "rowKey": "Id"@RIGHT@ }
          },
          "fields": [
            { "name": "TradeId", "type": "Symbol", "role": "Key" },
            { "name": "Kind", "type": "Symbol", "role": "Identity" },
            { "name": "Amount", "type": "Decimal", "scale": 2, "role": "Economic" }
          ],
          "normalization": {
            "left": {
              "identify": [
                { "rule": "symbol.map", "from": "Ref", "to": "TradeId" },
                { "rule": "symbol.map", "from": "Kind", "to": "Kind" }
              ],
              "parse": [ { "rule": "decimal.parse", "from": "@FROM@", "to": "Amount"@PARSEWHEN@ } ]
            },
            "right": {
              "identify": [
                { "rule": "symbol.map", "from": "Ref", "to": "TradeId" },
                { "rule": "symbol.map", "from": "Kind", "to": "Kind" }
              ],
              "parse": [ { "rule": "decimal.parse", "from": "Amt", "to": "Amount" } ]
            }
          },
          "paths": [ {
            "id": "p", "route": { "rule": "route.all" },
            "passes": [ { "id": "K", "pass": "match.naturalKey", "key": ["TradeId"] } ],
            "diff": { "fields": { "Amount": { @AMOUNT@ } } }
          } ]
        }
        """;

    private const string Columns = """, "columns": ["Id", "Ref", "Kind", "Amt", "Asset"]""";

    private const string Tolerance = """ "tolerance": { "absolute": 1 } """;

    private static string Profile(
        string left = "",
        string right = "",
        string from = "Amt",
        string parseWhen = "",
        string amount = Tolerance) =>
        Template
            .Replace("@FV@", "formatVersion", StringComparison.Ordinal)
            .Replace("@LEFT@", left, StringComparison.Ordinal)
            .Replace("@RIGHT@", right, StringComparison.Ordinal)
            .Replace("@FROM@", from, StringComparison.Ordinal)
            .Replace("@PARSEWHEN@", parseWhen, StringComparison.Ordinal)
            .Replace("@AMOUNT@", amount, StringComparison.Ordinal);

    private static CompiledProfile Compile(string json) =>
        Reconciler.Compile(ProfileDocument.Parse(json), RuleRegistry.CreateCore());

    private static ProfileError Refused(string json) =>
        Assert.Single(Assert.Throws<ProfileCompileException>(() => Compile(json)).Errors);

    private static string When(string field) => $$""", "when": { "field": "{{field}}", "equals": "Bond" }""";

    private static string Applicable(string field) =>
        $$""" "tolerance": { "absolute": 1 }, "applicableWhen": { "field": "{{field}}", "equals": "Bond" } """;

    private static string ToleranceWhen(string field) =>
        $$""" "tolerance": { "absolute": 1000, "when": { "field": "{{field}}", "notEquals": "Swap" } } """;

    [Fact]
    public void Without_a_columns_member_a_condition_on_a_raw_column_still_compiles()
    {
        Assert.NotNull(Compile(Profile(parseWhen: When("Asset"))));
        Assert.NotNull(Compile(Profile(parseWhen: When("AsetClass"))));
        Assert.NotNull(Compile(Profile(amount: Applicable("AsetClass"))));
        Assert.NotNull(Compile(Profile(amount: ToleranceWhen("AsetClass"))));
        Assert.NotNull(Compile(Profile(from: "Anything")));
    }

    [Fact]
    public void A_profile_hashes_differently_with_and_without_columns()
    {
        Assert.NotEqual(Compile(Profile()).Hash, Compile(Profile(Columns, Columns)).Hash, StringComparer.Ordinal);
    }

    [Fact]
    public void A_rule_condition_on_a_listed_column_compiles()
    {
        Assert.NotNull(Compile(Profile(Columns, Columns, parseWhen: When("Asset"))));
    }

    [Fact]
    public void A_rule_condition_on_a_misspelled_column_is_refused_with_the_name_and_the_side()
    {
        var error = Refused(Profile(Columns, Columns, parseWhen: When("AsetClass")));

        Assert.Equal("UnknownColumn", error.Code);
        Assert.Equal(
            "normalization.left.parse[0].when.field names 'AsetClass' on the left side, which is neither a declared field nor a column listed in sources.left.columns.",
            error.Message);
    }

    [Fact]
    public void A_rule_source_column_that_is_not_listed_is_refused()
    {
        var error = Refused(Profile(Columns, Columns, from: "Amtt"));

        Assert.Equal("UnknownColumn", error.Code);
        Assert.Equal(
            "normalization.left.parse[0].from names 'Amtt' on the left side, which is neither a declared field nor a column listed in sources.left.columns.",
            error.Message);
    }

    [Fact]
    public void The_check_is_per_side()
    {
        var right = """, "columns": ["Id", "Ref", "Kind"]""";

        var error = Refused(Profile(Columns, right));

        Assert.Equal("UnknownColumn", error.Code);
        Assert.Contains("normalization.right.parse[0].from names 'Amt' on the right side", error.Message, StringComparison.Ordinal);
        Assert.Contains("sources.right.columns", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_row_key_that_is_not_listed_is_refused()
    {
        var left = """, "columns": ["Ref", "Kind", "Amt"]""";

        var error = Refused(Profile(left));

        Assert.Equal("UnknownColumn", error.Code);
        Assert.Equal(
            "sources.left.rowKey names 'Id' on the left side, which is neither a declared field nor a column listed in sources.left.columns.",
            error.Message);
    }

    [Fact]
    public void A_declared_field_is_accepted_even_when_it_is_not_listed()
    {
        var onlyKeys = """, "columns": ["Id", "Ref", "Kind", "Amt"]""";

        Assert.NotNull(Compile(Profile(onlyKeys, onlyKeys, parseWhen: When("Kind"))));
        Assert.NotNull(Compile(Profile(onlyKeys, onlyKeys, parseWhen: When("TradeId"))));
        Assert.NotNull(Compile(Profile(onlyKeys, onlyKeys, from: "Amount")));
    }

    [Fact]
    public void An_empty_columns_list_still_switches_the_check_on()
    {
        var empty = """, "columns": []""";

        var errors = Assert.Throws<ProfileCompileException>(() => Compile(Profile(empty, empty))).Errors;

        Assert.All(errors, error => Assert.Equal("UnknownColumn", error.Code));
        Assert.Contains(errors, error => error.Message.StartsWith("sources.left.rowKey names 'Id'", StringComparison.Ordinal));
    }

    [Fact]
    public void A_diff_applicable_when_on_a_listed_column_compiles_and_on_a_misspelling_is_refused()
    {
        Assert.NotNull(Compile(Profile(Columns, Columns, amount: Applicable("Asset"))));

        var error = Refused(Profile(Columns, Columns, amount: Applicable("AsetClass")));

        Assert.Equal("UnknownColumn", error.Code);
        Assert.Equal(
            "Path 'p' applicableWhen for 'Amount' names 'AsetClass' on the left and right sides, which is neither a declared field nor a column listed in sources.left.columns or sources.right.columns.",
            error.Message);
    }

    [Fact]
    public void A_diff_tolerance_when_on_a_listed_column_compiles_and_on_a_misspelling_is_refused()
    {
        Assert.NotNull(Compile(Profile(Columns, Columns, amount: ToleranceWhen("Asset"))));

        var error = Refused(Profile(Columns, Columns, amount: ToleranceWhen("AsetClass")));

        Assert.Equal("UnknownColumn", error.Code);
        Assert.Contains("Path 'p' tolerance when for 'Amount' names 'AsetClass'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_diff_condition_on_a_declared_field_or_a_column_listed_on_one_side_compiles()
    {
        var leftOnly = """, "columns": ["Id", "Ref", "Kind", "Amt", "Asset"]""";
        var rightOnly = """, "columns": ["Id", "Ref", "Kind", "Amt"]""";

        Assert.NotNull(Compile(Profile(leftOnly, rightOnly, amount: Applicable("Asset"))));
        Assert.NotNull(Compile(Profile(leftOnly, rightOnly, amount: Applicable("Kind"))));
    }

    [Fact]
    public void A_diff_condition_is_not_checked_while_one_side_declares_no_columns()
    {
        Assert.NotNull(Compile(Profile(Columns, amount: Applicable("AsetClass"))));
        Assert.NotNull(Compile(Profile(right: Columns, amount: ToleranceWhen("AsetClass"))));
    }

    [Fact]
    public void A_rule_on_a_side_that_declares_columns_is_checked_while_the_other_side_is_not()
    {
        var error = Refused(Profile(Columns, parseWhen: When("AsetClass")));

        Assert.Equal("UnknownColumn", error.Code);
        Assert.Contains("on the left side", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_duplicate_column_is_refused()
    {
        var duplicated = """, "columns": ["Id", "Ref", "Kind", "Amt", "Ref"]""";

        var error = Refused(Profile(duplicated, Columns));

        Assert.Equal(new ProfileError("InvalidParameter", "sources.left.columns lists 'Ref' more than once."), error);
    }

    [Theory]
    [InlineData("""["Id", "", "Ref", "Kind", "Amt"]""", "sources.left.columns[1] is blank.")]
    [InlineData("""["Id", "Ref", "Kind", "Amt", "  "]""", "sources.left.columns[4] is blank.")]
    public void A_blank_column_is_refused(string list, string message)
    {
        var error = Refused(Profile(", \"columns\": " + list, Columns));

        Assert.Equal(new ProfileError("InvalidParameter", message), error);
    }

    [Theory]
    [InlineData("""{ "a": 1 }""")]
    [InlineData("\"Id\"")]
    [InlineData("null")]
    [InlineData("""["Id", 3]""")]
    public void A_columns_member_that_is_not_a_list_of_strings_is_refused_at_parse(string value)
    {
        var failure = Assert.Throws<ProfileCompileException>(() => ProfileDocument.Parse(Profile(", \"columns\": " + value)));

        Assert.Equal(
            new ProfileError("InvalidParameter", "sources.left.columns must be an array of column names (strings)."),
            Assert.Single(failure.Errors));
    }

    [Fact]
    public void A_trading_rule_column_parameter_is_checked()
    {
        const string Trading = """
            {
              "@FV@": 1,
              "profileId": "declared-columns-trading",
              "version": "1.0.0",
              "culture": "",
              "sources": {
                "left": { "rowKey": "Id", "columns": ["Id", "Ref", "Cls", "Cd", "Qy"] },
                "right": { "rowKey": "Id" }
              },
              "fields": [
                { "name": "TradeId", "type": "Symbol", "role": "Key" },
                { "name": "AssetClass", "type": "Symbol", "role": "Identity" },
                { "name": "Side", "type": "Symbol", "role": "Identity" }
              ],
              "normalization": {
                "left": {
                  "identify": [
                    { "rule": "symbol.map", "from": "Ref", "to": "TradeId" },
                    { "rule": "symbol.map", "from": "Cls", "to": "AssetClass" }
                  ],
                  "derive": [ { "rule": "side.resolve", "code": "Cd", "quantity": "@QUANTITY@" } ]
                },
                "right": {
                  "identify": [
                    { "rule": "symbol.map", "from": "Ref", "to": "TradeId" },
                    { "rule": "symbol.map", "from": "Cls", "to": "AssetClass" }
                  ],
                  "derive": [ { "rule": "side.resolve", "code": "Cd", "quantity": "Qy" } ]
                }
              },
              "paths": [ {
                "id": "p", "route": { "rule": "route.all" },
                "passes": [ { "id": "K", "pass": "match.naturalKey", "key": ["TradeId"] } ]
              } ]
            }
            """;
        var registry = TradingRulePack.AddTo(RuleRegistry.CreateCore());
        string Json(string quantity) =>
            Trading.Replace("@FV@", "formatVersion", StringComparison.Ordinal).Replace("@QUANTITY@", quantity, StringComparison.Ordinal);

        Assert.NotNull(Reconciler.Compile(ProfileDocument.Parse(Json("Qy")), registry));

        var failure = Assert.Throws<ProfileCompileException>(() => Reconciler.Compile(ProfileDocument.Parse(Json("Qty")), registry));

        var error = Assert.Single(failure.Errors);
        Assert.Equal("UnknownColumn", error.Code);
        Assert.Equal(
            "normalization.left.derive[0].quantity names 'Qty' on the left side, which is neither a declared field nor a column listed in sources.left.columns.",
            error.Message);
    }
}
