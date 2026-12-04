using System.Collections.Immutable;
using System.Data;
using System.Globalization;
using System.Net;
using RecDiffy.Extensions;
using RecDiffy.Results;

namespace RecDiffy.PublicDataDemo;

/// <summary>One symbol's line in one trade reporting facility's short-sale volume file.</summary>
public sealed record FacilityLine(string Facility, string Symbol, decimal Short, decimal ShortExempt, decimal Total);
