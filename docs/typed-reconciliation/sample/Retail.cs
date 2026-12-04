using RecDiffy;

public static class Retail
{
    public static void Run()
    {
        Console.WriteLine("=== Retail: POS sales vs card settlement ===");
        PosSale[] sales =
        [
            new("S-0001", "A1B2C3", "4242", 58.40m, new(2026, 11, 5)),
            new("S-0002", "D4E5F6", "1881", 120.00m, new(2026, 11, 5)),
            new("S-0003", "G7H8I9", "0005", 19.99m, new(2026, 11, 5)),
            new("S-0004", "G7H8I9", "0005", 19.99m, new(2026, 11, 5)),
            new("S-0005", "J1K2L3", "7777", 45.00m, new(2026, 11, 5)),
        ];
        Settlement[] settlements =
        [
            new("STL-001", "A1B2C3", "4242", 58.40m, 1.69m, new(2026, 11, 6)),
            new("STL-002", "D4E5F6", "1881", 132.00m, 3.83m, new(2026, 11, 6)),
            new("STL-003", "G7H8I9", "0005", 19.99m, 0.58m, new(2026, 11, 6)),
            new("STL-004", "M4N5O6", "3005", -60.00m, 0.00m, new(2026, 11, 6)),
        ];

        var result = RecBuilder.Between(sales, settlements)
            .MatchOn(sale => sale.AuthCode, settlement => settlement.Auth)
                .And(sale => sale.CardLast4, settlement => settlement.Last4)
            .Compare(sale => sale.Amount, settlement => settlement.Gross)
            .Run();

        Report.Print(result, sale => sale.SaleId, settlement => settlement.ProcessorRef);
        Console.WriteLine();
    }
}
