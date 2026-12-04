using RecDiffy.Results;

namespace RecDiffy;

internal sealed record ResidueCluster(Alignment Alignment, string? Code, string? PassId, IReadOnlyList<ConsolidatedRow> Rows, string? Key = null);
