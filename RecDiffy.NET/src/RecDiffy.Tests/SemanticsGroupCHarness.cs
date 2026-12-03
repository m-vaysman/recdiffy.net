using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Profiles for the Group C semantics checks. The same text is built with formatVersion 1 and with formatVersion 2, so each
// test can show that version 2 refuses it and that version 1 compiles it as it always did. The profiles are built from
// ordinary strings, so the profile corpus, which parses every raw string that holds the key, does not read them.
internal static class SemanticsGroupCHarness
{
    public static readonly string[] DefaultColumns = ["Id", "Ref", "Amt"];

    public static string DefaultFields => string.Join(", ", KeyField, Field("Amount", "Decimal", "Economic", 2));

    public static string Columns(string[]? names) =>
        names is null ? "" : ", \"columns\": [" + string.Join(", ", names.Select(name => "\"" + name + "\"")) + "]";

    public static string Sources(string[]? left, string[]? right) =>
        "\"sources\": { \"left\": { \"rowKey\": \"Id\"" + Columns(left) + " }, \"right\": { \"rowKey\": \"Id\"" + Columns(right) + " } }";

    public static string SideOf(string[] identify, string[] parse, string[]? derive = null, string[]? validate = null, string validateName = "validate") =>
        "{ \"identify\": [ " + string.Join(", ", identify) + " ], \"parse\": [ " + string.Join(", ", parse) + " ], \"derive\": [ "
        + string.Join(", ", derive ?? []) + " ], \"" + validateName + "\": [ " + string.Join(", ", validate ?? []) + " ] }";

    public static string Pass(string pass = "match.naturalKey", string members = "\"key\": [ \"TradeId\" ]", string id = "P1") =>
        "{ \"id\": \"" + id + "\", \"pass\": \"" + pass + "\", " + members + " }";

    public static string PathOf(string passes, string diffFields = "") =>
        "{ \"id\": \"all\", \"route\": { \"rule\": \"route.all\" },\n    \"passes\": [ " + passes + " ],\n    \"diff\": { \"fields\": { " + diffFields + " } } }";

    // Both sides read the same way. Pass null for columns to leave the member out.
    public static string Build(
        int version = 2,
        string? fields = null,
        string[]? identify = null,
        string[]? parse = null,
        string[]? derive = null,
        string[]? validate = null,
        string validateName = "validate",
        string? passes = null,
        string diffFields = "",
        string[]? columns = null,
        string[]? rightColumns = null,
        bool columnsListed = true,
        string extra = "",
        string? limits = null) =>
        "{ \"formatVersion\": " + version.ToString(CultureInfo.InvariantCulture) + ", \"profileId\": \"semantics-c\", \"version\": \"1.0.0\", \"culture\": \"en-US\",\n"
        + "  " + Sources(columnsListed ? columns ?? DefaultColumns : null, columnsListed ? rightColumns ?? columns ?? DefaultColumns : null) + ",\n"
        + (limits is null ? "" : "  \"limits\": " + limits + ",\n")
        + "  \"fields\": [ " + (fields ?? DefaultFields) + " ],\n"
        + "  \"normalization\": { \"left\": " + SideOf(identify ?? [KeyRule], parse ?? [Number("Amt", "Amount")], derive, validate, validateName)
        + ", \"right\": " + SideOf(identify ?? [KeyRule], parse ?? [Number("Amt", "Amount")], derive, validate, validateName) + " }"
        + extra + ",\n"
        + "  \"paths\": [ " + PathOf(passes ?? Pass(), diffFields) + " ]\n}";

    public static RuleRegistry Registry => TradingRulePack.AddTo(RuleRegistry.CreateCore());

    public static CompiledProfile Compile(string json) => Reconciler.Compile(ProfileDocument.Parse(json), Registry);

    public static IReadOnlyList<ProfileError> Refusal(string json) =>
        Assert.Throws<ProfileCompileException>(() => Compile(json)).Errors;

    public static ProfileError Only(string json) => Assert.Single(Refusal(json));

}
