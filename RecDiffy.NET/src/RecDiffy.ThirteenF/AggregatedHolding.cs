using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace RecDiffy.ThirteenF;

internal sealed record AggregatedHolding(
    string Cusip,
    string PutCallKey,
    string AmountType,
    string Issuer,
    string TitleOfClass,
    string? PutCall,
    decimal Shares,
    decimal ValueUsd);
