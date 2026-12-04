using RecDiffy.Results;

namespace RecDiffy.Capacity;

internal sealed record ReportScaling(int FromSize, int ToSize, double SecondsRatio, double RowsRatio, double Exponent, string Verdict);
