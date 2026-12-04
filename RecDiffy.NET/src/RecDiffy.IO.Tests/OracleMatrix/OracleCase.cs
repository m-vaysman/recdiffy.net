using RecDiffy.Results;

namespace RecDiffy.IO.Tests.OracleMatrix;

// One case of an oracle file, in the file's own words: its label, and the left and right row keys it names.
// A lifecycle case names its surviving report; a break names the field the oracle blames; a near-match its deltas.
internal sealed record OracleCase(string Id, string Label, IReadOnlyList<string> Left, IReadOnlyList<string> Right)
{
    public string? Survivor { get; init; }

    public IReadOnlyList<string> BreakFields { get; init; } = [];

    public IReadOnlyList<OracleDelta> Deltas { get; init; } = [];

    public CaseKind Kind => OracleLabels.Kind(Label);
}
