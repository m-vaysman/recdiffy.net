using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using RecDiffy.Extensions;
using RecDiffy.Results;

namespace RecDiffy.PublicDataDemo;

/// <summary>A day of the Daily Treasury Statement: issues minus redemptions, in total and by our holder mapping, in millions.</summary>
public sealed record DtsDay(DateOnly Date, int Lines, decimal Net, decimal Intragovernmental, decimal Public);
