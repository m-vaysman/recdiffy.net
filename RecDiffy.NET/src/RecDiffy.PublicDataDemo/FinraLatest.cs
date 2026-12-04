using System.Collections.Immutable;
using System.Data;
using System.Globalization;
using System.Net;
using RecDiffy.Extensions;
using RecDiffy.Results;

namespace RecDiffy.PublicDataDemo;

/// <summary>The newest FINRA day and its result, which the FINRA tab shows in full.</summary>
internal sealed record FinraLatest(FinraDay Day, RecResult<ConsolidatedLine, FacilityLine> Result);
