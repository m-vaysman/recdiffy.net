namespace RecDiffy.Fix;

internal sealed record FixGroup(int CountTag, IReadOnlyList<FixNode> Entries);
