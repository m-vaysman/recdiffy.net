using RecDiffy;

// ---------- Retail payments: POS sales vs card processor settlement ----------

public sealed record PosSale(string SaleId, string AuthCode, string CardLast4, decimal Amount, DateOnly BusinessDate);
