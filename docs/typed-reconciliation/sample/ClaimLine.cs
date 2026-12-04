using RecDiffy;

// ---------- Healthcare billing: submitted claim lines vs payer remittance ----------

public sealed record ClaimLine(string ClaimId, string Cpt, DateOnly ServiceDate, decimal Billed, decimal ExpectedAllowed);
