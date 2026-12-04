using RecDiffy;

public static class Healthcare
{
    public static void Run()
    {
        Console.WriteLine("=== Healthcare: claim lines vs payer remittance ===");
        ClaimLine[] claims =
        [
            new("CLM-3001", "99213", new(2026, 10, 14), 180.00m, 92.50m),
            new("CLM-3001", "85025", new(2026, 10, 14), 45.00m, 10.80m),
            new("CLM-3002", "99214", new(2026, 10, 15), 250.00m, 130.00m),
            new("CLM-3003", "93000", new(2026, 10, 16), 95.00m, 17.20m),
            new("CLM-3004", "99203", new(2026, 10, 20), 210.00m, 110.00m),
        ];
        RemitLine[] remittance =
        [
            new("CLM-3001", "99213", new(2026, 10, 14), 92.50m, 72.50m),
            new("CLM-3001", "85025", new(2026, 10, 14), 10.80m, 10.80m),
            new("CLM-3002", "99214", new(2026, 10, 15), 112.00m, 89.60m),
            new("CLM-3003", "93000", new(2026, 10, 16), 17.00m, 17.00m),
            new("CLM-2987", "99212", new(2026, 9, 30), 61.00m, 61.00m),
        ];

        var result = RecBuilder.Between(claims, remittance)
            .MatchOn(claim => claim.ClaimId, remit => remit.PayerClaimRef)
                .And(claim => claim.Cpt, remit => remit.ProcedureCode)
            .Compare(claim => claim.ServiceDate, remit => remit.DateOfService)
            .Compare(claim => claim.ExpectedAllowed, remit => remit.Allowed, tolerance: 1.00m)
            .Run();

        Report.Print(result, claim => $"{claim.ClaimId}/{claim.Cpt}", remit => $"{remit.PayerClaimRef}/{remit.ProcedureCode}");
        Console.WriteLine();
    }
}
