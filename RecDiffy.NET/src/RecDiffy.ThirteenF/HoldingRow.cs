namespace RecDiffy.ThirteenF;

public sealed record HoldingRow(
    string Cusip,
    string Issuer,
    string TitleOfClass,
    string? PutCall,
    HoldingStatus Status,
    decimal? PriorShares,
    decimal? CurrentShares,
    decimal? SharesChangePct,
    decimal? PriorValueUsd,
    decimal? CurrentValueUsd,
    decimal? ValueChangePct);
