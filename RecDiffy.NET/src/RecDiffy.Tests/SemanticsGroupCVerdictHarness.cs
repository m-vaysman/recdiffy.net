using System.Globalization;
using RecDiffy.Results;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Profiles for the Group C semantics: the same profile text is run under formatVersion 1 and under formatVersion 2, so each
// test can say what version 1 gives (today's result, unchanged) and what version 2 gives. Both sides list their columns,
// read from the header of the table they are given, so the profile still compiles under the strict reader.
internal static class SemanticsGroupCVerdictHarness
{
    public static string Document(int version, string[] fields, string left, string right, string header, string paths, string? consolidation = null)
    {
        var columns = string.Join(", ", header.Split(',').Select(column => "\"" + column + "\""));
        return "{ \"formatVersion\": " + version.ToString(CultureInfo.InvariantCulture) + ", \"profileId\": \"semantics-c\", \"version\": \"1.0.0\", \"culture\": \"en-US\",\n"
            + "  \"sources\": { \"left\": { \"rowKey\": \"Id\", \"columns\": [ " + columns + " ] }, \"right\": { \"rowKey\": \"Id\", \"columns\": [ " + columns + " ] } },\n"
            + "  \"fields\": [ " + string.Join(", ", fields) + " ],\n"
            + "  \"normalization\": { \"left\": " + left + ", \"right\": " + right + " },\n"
            + (consolidation is null ? "" : "  \"consolidation\": " + consolidation + ",\n")
            + "  \"paths\": [ " + paths + " ]\n}";
    }

    public static string PairPath(string diffFields = "", string key = "TradeId") =>
        "{ \"id\": \"all\", \"route\": { \"rule\": \"route.all\" },\n"
        + "    \"passes\": [ { \"id\": \"P1\", \"pass\": \"match.naturalKey\", \"key\": [ \"" + key + "\" ] } ],\n"
        + "    \"diff\": { \"fields\": { " + diffFields + " } } }";

    public static string GroupPath(string block, string conserve, string diffFields = "") =>
        "{ \"id\": \"all\", \"route\": { \"rule\": \"route.all\" },\n"
        + "    \"passes\": [ { \"id\": \"G1\", \"pass\": \"match.groupSum\", \"block\": " + block + ", \"conserve\": " + conserve + ", \"many\": \"left\" } ],\n"
        + "    \"diff\": { \"fields\": { " + diffFields + " } } }";

    public static string BothSides(string side) => "{ \"left\": " + side + ", \"right\": " + side + " }";

    public static string LeftOnly(string side) => "{ \"left\": " + side + " }";

    public const string Packages = "{ \"packages\": [ { \"link\": \"TradeId\", \"role\": \"Leg\", \"requiredRoles\": [ \"PAY\", \"REC\" ]@AGGREGATE@ } ] }";

    public static string PackageOf(string aggregate = "") => Packages.Replace("@AGGREGATE@", aggregate, StringComparison.Ordinal);

    public static string LegField => "{ \"name\": \"Leg\", \"type\": \"Symbol\", \"role\": \"Package\" }";

    public static string InstrumentField => "{ \"name\": \"Instrument\", \"type\": \"Symbol\", \"role\": \"Key\" }";

    public static string InstrumentRule => Symbol("Sym", "Instrument");

    // The one entry of a run that matched.
    public static ResultEntry Matched(IReconciliationResult result) => Assert.Single(result.Entries, entry => entry.Alignment == Alignment.Matched);

    // Field:Outcome:Cause:Left:Right for each of an entry's differences, by field.
    public static string Diffs(ResultEntry entry) =>
        string.Join(
            " | ",
            entry.Diffs.OrderBy(diff => diff.Field.Name, StringComparer.Ordinal)
                .Select(diff => $"{diff.Field.Name}:{diff.Outcome}:{diff.Cause}:{diff.Left.Reason}:{diff.Right.Reason}"));

    // Field:State:Left:Right for each of an entry's evidence items.
    public static string Evidence(ResultEntry entry) =>
        string.Join(" | ", entry.Evidence.Select(item => $"{item.Field.Name}:{item.State}:{item.Left}:{item.Right}"));
}
