using System.Collections.Immutable;

namespace RecDiffy.Results;

public sealed record SideBySideLine(string Row, string Column, ImmutableDictionary<string, SideBySideCell> Cells);
