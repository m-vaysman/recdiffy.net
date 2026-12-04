namespace RecDiffy.ThirteenF;

public sealed record FilingRef(string Cik, DateOnly PeriodOfReport, DateOnly Filed, string AccessionNumber, string FormType);
