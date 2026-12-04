using System.Globalization;

namespace RecDiffy.Capacity;

internal sealed record RawTrade(
    string TradeId,
    string Counterparty,
    string Instrument,
    string TradeDate,
    string Side,
    string Currency,
    string Quantity,
    string Price,
    string NetCash);
