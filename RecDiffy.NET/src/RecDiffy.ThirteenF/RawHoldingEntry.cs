using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace RecDiffy.ThirteenF;

internal sealed record RawHoldingEntry(
    string Cusip,
    string Issuer,
    string TitleOfClass,
    string? PutCall,
    string AmountType,
    decimal Shares,
    decimal ValueUsd,
    int Sequence);
