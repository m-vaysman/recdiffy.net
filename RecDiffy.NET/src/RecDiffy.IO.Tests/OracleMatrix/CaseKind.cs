using RecDiffy.Results;

namespace RecDiffy.IO.Tests.OracleMatrix;

internal enum CaseKind
{
    Exact,
    WithinTolerance,
    Break,
    Allocation,
    MultiLeg,
    Lifecycle,
    LeftOnly,
    RightOnly,
    Ambiguous,
}
