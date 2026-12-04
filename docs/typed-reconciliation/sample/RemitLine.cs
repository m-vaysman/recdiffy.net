using RecDiffy;

public sealed record RemitLine(string PayerClaimRef, string ProcedureCode, DateOnly DateOfService, decimal Allowed, decimal Paid);
