using System.Collections.Immutable;
using System.Data;
using System.Globalization;
using System.Net;
using RecDiffy.Extensions;
using RecDiffy.Results;

namespace RecDiffy.PublicDataDemo;

/// <summary>One symbol's line in FINRA's consolidated NMS short-sale volume file.</summary>
public sealed record ConsolidatedLine(string Symbol, decimal Short, decimal ShortExempt, decimal Total, string Markets);
