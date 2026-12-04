namespace RecDiffy.Fix;

// A message's fields as a tree: the fields at one level, and the repeating groups that start there.
internal sealed record FixNode(IReadOnlyList<FixField> Fields, IReadOnlyList<FixGroup> Groups);
