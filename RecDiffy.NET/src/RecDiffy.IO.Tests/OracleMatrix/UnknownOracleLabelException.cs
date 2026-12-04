using RecDiffy.Results;

namespace RecDiffy.IO.Tests.OracleMatrix;

internal sealed class UnknownOracleLabelException(string label)
    : Exception($"Oracle label '{label}' is not in the spec's §6.5 vocabulary, so the test cannot say what the engine should do.")
{
    public string Label { get; } = label;
}
