using System.Collections.Immutable;
using RecDiffy.Results;

namespace RecDiffy.PublicDataDemo;

/// <summary>One run of the Treasury reconciliation at one tolerance.</summary>
internal sealed record ToleranceRun(decimal Tolerance, RunSummary Summary, int TotalBreaks, int SplitBreaks);
