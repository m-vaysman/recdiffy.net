using System.Collections.Immutable;
using System.Data;
using System.Globalization;
using System.Net;
using RecDiffy.Extensions;
using RecDiffy.Results;

namespace RecDiffy.PublicDataDemo;

/// <summary>One day's run, kept for the history grid after the day's result is dropped.</summary>
internal sealed record FinraRun(DateOnly Date, int Symbols, int FacilityRows, RunSummary Summary, TimeSpan Elapsed);
