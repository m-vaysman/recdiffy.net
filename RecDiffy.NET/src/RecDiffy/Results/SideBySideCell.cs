using System.Collections.Immutable;

namespace RecDiffy.Results;

public readonly record struct SideBySideCell(decimal Left, decimal Right, decimal Delta, decimal LeftOnly, decimal RightOnly, decimal MatchedDelta);
