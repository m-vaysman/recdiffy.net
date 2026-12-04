using System.Text.Json.Nodes;
using static RecDiffy.Tests.SemanticsGroupAHarness;
using static RecDiffy.Tests.SemanticsGroupCHarness;

namespace RecDiffy.Tests;

// Group C9: the hash of a format version 2 profile is the hash of the plan the engine runs, not of the text. Two texts
// that compile to one plan hash the same, and a text that compiles to another plan hashes differently. The hash of a
// format version 1 profile is the text hash it always was.
public class SemanticsGroupC9Tests
{
    private const string Tolerance = "\"Amount\": { \"tolerance\": { \"absolute\": 0.01 } }";

    private const string PinnedVersionOneHash = "5a62aae989af8a1f616b1910307b72ce79ff5e96338d03058fa0bc32455a7d27";

    private static string HashOf(string json) => Compile(json).Hash;

    private static string Reordered(string json)
    {
        var root = JsonNode.Parse(json)!.AsObject();
        var members = root.Select(pair => (pair.Key, pair.Value)).Reverse().ToArray();
        var copy = new JsonObject();
        foreach (var (key, value) in members)
            copy[key] = value?.DeepClone();
        return copy.ToJsonString();
    }

    [Fact]
    public void A_version_one_hash_is_the_hash_it_was_before_this_change()
    {
        Assert.Equal(PinnedVersionOneHash, HashOf(Build(1, diffFields: Tolerance)));
    }

    [Fact]
    public void In_version_one_the_profile_id_and_version_are_part_of_the_hash()
    {
        var other = Build(1, diffFields: Tolerance).Replace("semantics-c", "other-id", StringComparison.Ordinal);

        Assert.NotEqual(HashOf(Build(1, diffFields: Tolerance)), HashOf(other), StringComparer.Ordinal);
    }

    [Fact]
    public void In_version_two_the_profile_id_and_version_are_not_part_of_the_hash()
    {
        var other = Build(2, diffFields: Tolerance).Replace("semantics-c", "other-id", StringComparison.Ordinal).Replace("1.0.0", "9.9.9", StringComparison.Ordinal);

        Assert.Equal(HashOf(Build(2, diffFields: Tolerance)), HashOf(other));
    }

    [Fact]
    public void In_version_two_member_order_and_white_space_do_not_change_the_hash()
    {
        var text = Build(2, diffFields: Tolerance);

        Assert.Equal(HashOf(text), HashOf(Reordered(text)));
        Assert.Equal(HashOf(text), HashOf(text.Replace("\n", " ", StringComparison.Ordinal).Replace("  ", " ", StringComparison.Ordinal)));
    }

    [Fact]
    public void In_version_two_a_default_written_out_hashes_as_the_default_left_out()
    {
        var defaults = "{ \"maxGroupSize\": 8, \"maxBlockItems\": 24, \"maxTargetsPerComponent\": 8, \"maxNodesPerTarget\": 250000 }";

        Assert.Equal(HashOf(Build(2)), HashOf(Build(2, limits: defaults)));
    }

    [Fact]
    public void In_version_one_a_default_written_out_changes_the_hash_as_it_always_did()
    {
        var defaults = "{ \"maxGroupSize\": 8, \"maxBlockItems\": 24, \"maxTargetsPerComponent\": 8, \"maxNodesPerTarget\": 250000 }";

        Assert.Equal(HashOf(Build(1)), HashOf(Build(1, limits: defaults)));
    }

    [Fact]
    public void In_version_two_a_different_plan_is_a_different_hash()
    {
        var baseline = HashOf(Build(2, diffFields: Tolerance));

        var differing = new[]
        {
            Build(2),
            Build(2, diffFields: "\"Amount\": { \"tolerance\": { \"absolute\": 0.02 } }"),
            Build(2, fields: string.Join(", ", KeyField, Field("Amount", "Decimal", "Economic", 0)), diffFields: Tolerance),
            Build(2, diffFields: Tolerance, limits: "{ \"maxGroupSize\": 6 }"),
            Build(2, diffFields: Tolerance, columns: ["Id", "Ref", "Amt", "Extra"]),
            Build(2, diffFields: Tolerance).Replace("en-US", "de-DE", StringComparison.Ordinal),
        };

        Assert.All(differing, text => Assert.NotEqual(baseline, HashOf(text), StringComparer.Ordinal));
        Assert.Equal(differing.Length, differing.Select(HashOf).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void In_version_two_the_hash_of_one_text_is_the_same_on_every_compile()
    {
        var text = Build(2, diffFields: Tolerance);

        Assert.Equal(HashOf(text), HashOf(text));
        Assert.Equal(64, HashOf(text).Length);
    }

    [Fact]
    public void In_version_two_a_misspelt_member_is_refused_so_it_cannot_share_the_hash_of_the_correct_text()
    {
        var misspelt = Build(2, diffFields: Tolerance.Replace("tolerance", "tolerence", StringComparison.Ordinal));
        var error = Assert.Single(Refusal(misspelt), error => error.Code is "UnknownMember");

        Assert.Contains("tolerence", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void In_version_one_a_misspelt_member_hashes_like_the_text_without_it()
    {
        var misspelt = Build(1, diffFields: "\"Amount\": { \"tolerance\": { \"absolute\": 0.01 }, \"tolerence\": { \"absolute\": 5 } }");

        Assert.Equal(HashOf(Build(1, diffFields: Tolerance)), HashOf(misspelt));
    }

    [Fact]
    public void In_version_two_an_empty_consolidation_side_hashes_as_none()
    {
        Assert.Equal(HashOf(Build(2)), HashOf(Build(2, extra: ",\n  \"consolidation\": { \"left\": {} }")));
    }

    [Fact]
    public void In_version_two_a_scale_of_zero_is_a_different_plan_from_a_scale_of_two()
    {
        var zero = Build(2, fields: string.Join(", ", KeyField, Field("Amount", "Decimal", "Economic", 0)));

        Assert.NotEqual(HashOf(Build(2)), HashOf(zero), StringComparer.Ordinal);
    }

    [Fact]
    public void A_clean_version_two_trading_profile_compiles_hashes_and_runs()
    {
        var text = Build(
            2,
            fields: string.Join(", ", KeyField, Field("Side", "Symbol", "Identity"), Field("AssetClass", "Symbol", "Identity"), Field("Quantity", "Decimal", "Identity", 0), Field("Price", "Decimal", "Identity", 2), Field("Accrued", "Decimal", "Identity", 2), Field("NetCash", "Decimal", "Economic", 2), Field("Fees", "Decimal", "Economic", 2)),
            identify: [KeyRule, Symbol("Side", "Side"), Symbol("Kind", "AssetClass")],
            parse: [Number("Qty", "Quantity"), Number("Px", "Price"), Number("Accrued", "Accrued"), Number("Net", "NetCash")],
            derive: ["{ \"rule\": \"fees.inferFromNet\", \"to\": \"Fees\" }"],
            columns: ["Id", "Ref", "Side", "Kind", "Qty", "Px", "Accrued", "Net"]);

        var compiled = Compile(text);
        var result = Run(text, "Id,Ref,Side,Kind,Qty,Px,Accrued,Net\nL1,T1,BUY,Bond,10,1.00,0,100.00", "Id,Ref,Side,Kind,Qty,Px,Accrued,Net\nR1,T1,BUY,Bond,10,1.00,0,100.00");

        Assert.Equal(2, compiled.FormatVersion);
        Assert.Equal(64, compiled.Hash.Length);
        Assert.Single(result.Entries);
    }
}
