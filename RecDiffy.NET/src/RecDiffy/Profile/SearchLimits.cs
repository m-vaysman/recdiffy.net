using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

public sealed record SearchLimits(int MaxGroupSize, int MaxBlockItems, int MaxTargetsPerComponent, int MaxNodesPerTarget)
{
    public static SearchLimits Default { get; } = new(8, 24, 8, 250_000);
}
