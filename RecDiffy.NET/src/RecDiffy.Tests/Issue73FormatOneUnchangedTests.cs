using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// The read contract belongs to format version 2. A format version 1 profile keeps the hash, the public plan and the plan's
// canonical text it had before the read contract existed. Goldens/issue73-format1.txt holds, for every format version 1 profile
// that compiled then, a digest of the three, keyed by a digest of the profile text. A profile added later is not pinned.
public class Issue73FormatOneUnchangedTests
{
    private const int PinnedInTestSources = 200;

    private static readonly RuleRegistry Registry = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static readonly string Goldens = Path.Combine(ProfileCorpus.Source, "RecDiffy.Tests", "Goldens");

    private static readonly string TestData = Path.Combine(ProfileCorpus.RepoRoot(), "RecDiffy.NET", "test-data", "fix-reconciliation");

    private static readonly string[] ProfileFiles =
    [
        Path.Combine(TestData, "allocations.profile.json"),
        Path.Combine(TestData, "executions.profile.json"),
        Path.Combine(TestData, "fills.profile.json"),
        Path.Combine(TestData, "generic-bond-allocations.profile.json"),
        Path.Combine(TestData, "generic-equity-allocations.profile.json"),
        Path.Combine(TestData, "generic-fills.profile.json"),
        Path.Combine(TestData, "generic-futures-allocations.profile.json"),
        Path.Combine(TestData, "generic-orders.profile.json"),
        Path.Combine(TestData, "orders.profile.json"),
        Path.Combine(TestData, "trades.profile.json"),
        Path.Combine(Goldens, "every-key.profile.json"),
    ];

    [Fact]
    public void Every_format_1_profile_in_the_test_sources_keeps_its_hash_and_its_plan()
    {
        var pinned = Pinned();
        var current = ProfileCorpus.Profiles
            .Select(pair => new Pin(pair.Key, TextKey(pair.Value), Digest(pair.Value)))
            .Where(profile => profile.Digest is not null)
            .ToArray();

        var changed = current
            .Where(profile => pinned.TryGetValue(profile.Key, out var digest) && string.Equals(digest, profile.Digest, StringComparison.Ordinal) is false)
            .ToArray();
        var found = current.Select(profile => profile.Key).Where(pinned.ContainsKey).Distinct(StringComparer.Ordinal).Count();

        Assert.True(changed.Length == 0 && found >= PinnedInTestSources, Failure("issue73-format1.sources.actual.txt", changed, found, current));
    }

    [Fact]
    public void Every_profile_file_keeps_its_hash_and_its_plan()
    {
        var pinned = Pinned();
        var current = ProfileFiles
            .Select(file => (Id: Path.GetFileName(file), Text: File.ReadAllText(file).ReplaceLineEndings("\n")))
            .Select(profile => new Pin(profile.Id, TextKey(profile.Text), Digest(profile.Text)))
            .ToArray();

        var changed = current
            .Where(profile => profile.Digest is null || pinned.TryGetValue(profile.Key, out var digest) is false || string.Equals(digest, profile.Digest, StringComparison.Ordinal) is false)
            .ToArray();

        Assert.True(changed.Length == 0, Failure("issue73-format1.files.actual.txt", changed, current.Length, current));
    }

    [Fact]
    public void The_digest_follows_the_hash_and_the_plan()
    {
        var text = File.ReadAllText(Path.Combine(TestData, "trades.profile.json")).ReplaceLineEndings("\n");
        var renamed = text.Replace("\"profileId\": \"", "\"profileId\": \"other-", StringComparison.Ordinal);
        var rounded = text.Replace("\"formatVersion\": 1,", "\"formatVersion\": 1, \"rounding\": { \"midpoint\": \"AwayFromZero\" },", StringComparison.Ordinal);

        Assert.NotNull(Digest(text));
        Assert.Equal(Digest(text), Digest(text + "\n"), StringComparer.Ordinal);
        Assert.NotEqual(Digest(text), Digest(renamed), StringComparer.Ordinal);
        Assert.NotEqual(Digest(text), Digest(rounded), StringComparer.Ordinal);
        Assert.Equal(Sorted("""{"b":[{"d":1,"c":2}],"a":null}"""), Sorted("""{"a":null,"b":[{"c":2,"d":1}]}"""), StringComparer.Ordinal);
    }

    private static Dictionary<string, string> Pinned() =>
        File.ReadAllLines(Path.Combine(Goldens, "issue73-format1.txt"))
            .Where(line => line.Length > 0)
            .Select(line => line.Split(' '))
            .ToDictionary(parts => parts[0], parts => parts[1], StringComparer.Ordinal);

    // The failure names the profiles and writes what every profile is now, so a deliberate change can be read line by line.
    private static string Failure(string file, IReadOnlyList<Pin> changed, int found, IReadOnlyList<Pin> current)
    {
        var actual = Path.Combine(AppContext.BaseDirectory, file);
        File.WriteAllLines(actual, current
            .Where(profile => profile.Digest is not null)
            .DistinctBy(profile => profile.Key, StringComparer.Ordinal)
            .OrderBy(profile => profile.Key, StringComparer.Ordinal)
            .Select(profile => profile.Key + " " + profile.Digest));
        return $"{changed.Count.ToInvariant()} format version 1 profiles changed their hash or their plan, and {found.ToInvariant()} pinned profiles were found: "
            + $"{string.Join(", ", changed.Take(20).Select(profile => profile.Id))}. What every profile is now is in {actual}.";
    }

    // Null for a profile that is not format version 1, or that does not compile.
    private static string? Digest(string text) =>
        Compile(text) is { FormatVersion: 1 } compiled
            ? Sha(compiled.Hash + "\n" + Sorted(JsonSerializer.Serialize(compiled.Plan)) + "\n" + PlanHash.Canonical(compiled))
            : null;

    private static CompiledProfile? Compile(string text)
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            return Reconciler.Compile(ProfileDocument.Parse(text), Registry);
        }
        catch (Exception exception) when (exception is ProfileCompileException or InvalidOperationException or ArgumentException or KeyNotFoundException or FormatException)
        {
            return null;
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    private static string TextKey(string text) => Sha(text)[..24];

    private static string Sha(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    // The plan holds dictionaries whose order is not fixed between two processes, so every object is written with its members sorted.
    private static string Sorted(string json) => Sort(JsonNode.Parse(json))?.ToJsonString() ?? "null";

    private static JsonNode? Sort(JsonNode? node) => node switch
    {
        JsonObject members => new JsonObject(members.OrderBy(member => member.Key, StringComparer.Ordinal).Select(member => KeyValuePair.Create(member.Key, Sort(member.Value)))),
        JsonArray items => new JsonArray([.. items.Select(Sort)]),
        null => null,
        _ => node.DeepClone(),
    };

    private sealed record Pin(string Id, string Key, string? Digest);
}
