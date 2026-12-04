using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;

namespace RecDiffy.Fix;

/// <summary>Flattened rows, and the messages that made none.</summary>
public sealed record FixFlat(
    IReadOnlyList<FrozenDictionary<string, string?>> Rows,
    IReadOnlyList<FixSkipped> Skipped,
    IReadOnlyList<FixRejected> Rejected);
