using System.Text.Json.Serialization;
using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>One matching pass, with the defaults the engine applies filled in.</summary>
/// <param name="Id">The pass's id.</param>
/// <param name="Pass">The pass kind, such as <c>match.naturalKey</c>.</param>
/// <param name="Key">The key fields of a pair pass. A <c>match.sharedRef</c> pass with none declared has the engine's default key. Empty for a group pass.</param>
/// <param name="Block">The block fields of a group pass. Empty for a pair pass.</param>
/// <param name="Conserve">The fields a group pass sums and conserves. Empty for a pair pass.</param>
/// <param name="Many">The side that holds the many rows of a group pass, or null for a pair pass.</param>
/// <param name="BucketFields">The fields that decide which rows can meet: the key of a pair pass, the block of a group pass.</param>
/// <param name="MaxGroupSize">The largest group the pass searches. A <c>match.sharedRef</c> pass always uses the profile's limit.</param>
public sealed record PassPlan(
    string Id,
    string Pass,
    IReadOnlyList<string> Key,
    IReadOnlyList<string> Block,
    IReadOnlyList<string> Conserve,
    Side? Many,
    IReadOnlyList<string> BucketFields,
    int MaxGroupSize)
{
    /// <summary>Format version 2: for each conserved field that declares one, the absolute tolerance within which a group's sum still conserves the value on the one side. A field that is absent conserves exactly, and so does one that declares 0, so neither is listed.</summary>
    public IReadOnlyDictionary<string, decimal> ConserveTolerance { get; init; } = System.Collections.Immutable.ImmutableDictionary<string, decimal>.Empty;
}
