using System.Collections.Immutable;

namespace RecDiffy.Results;

public sealed record SideBySideSpec(
    IReadOnlyList<string> Rows,
    IReadOnlyList<string> Columns,
    IReadOnlyList<MeasureSpec> Measures,
    FilterSpec? Filter);
