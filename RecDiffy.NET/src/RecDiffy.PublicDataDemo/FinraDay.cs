using System.Collections.Immutable;
using System.Data;
using System.Globalization;
using System.Net;
using RecDiffy.Extensions;
using RecDiffy.Results;

namespace RecDiffy.PublicDataDemo;

/// <summary>One trading day: the consolidated file, the facility files, and how many files' trailer counts matched their rows.</summary>
internal sealed record FinraDay(DateOnly Date, ImmutableArray<ConsolidatedLine> Consolidated, ImmutableArray<FacilityLine> Facilities, int Files, int TrailersAgreeing);
