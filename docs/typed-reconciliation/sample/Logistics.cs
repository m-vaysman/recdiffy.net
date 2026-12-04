using RecDiffy;

public static class Logistics
{
    public static void Run()
    {
        Console.WriteLine("=== Logistics: carrier deliveries vs dock receipts ===");
        CarrierDelivery[] deliveries =
        [
            new("1Z999AA10123456784", "PO-7781", "CHAIR-01", 12, 240.0m, new(2026, 11, 3)),
            new("1Z999AA10123456785", "PO-7781", "DESK-02", 8, 410.0m, new(2026, 11, 3)),
            new("1Z999AA10123456786", "PO-7782", "LAMP-03", 20, 96.0m, new(2026, 11, 4)),
            new("1Z999AA10123456787", "PO-7783", "SHELF-04", 5, 150.0m, new(2026, 11, 4)),
            new("1Z999AA10123456788", "PO-7784", "RUG-05", 3, 45.0m, new(2026, 11, 5)),
        ];
        DockReceipt[] receipts =
        [
            new("RCV-9001", "1Z999AA10123456784", "PO-7781", "CHAIR-01", 12, 240.0m, new(2026, 11, 3, 14, 10, 0)),
            new("RCV-9002", "1Z999AA10123456785", "PO-7781", "DESK-02", 8, 409.6m, new(2026, 11, 3, 14, 25, 0)),
            new("RCV-9003", "1Z999AA10123456786", "PO-7782", "LAMP-03", 18, 86.4m, new(2026, 11, 4, 9, 5, 0)),
            new("RCV-9004", "1Z999AA1012345678", "PO-7783", "SHELF-04", 5, 150.0m, new(2026, 11, 4, 11, 40, 0)),
            new("RCV-9006", null, "PO-7790", "CHAIR-01", 4, 80.0m, new(2026, 11, 5, 16, 0, 0)),
        ];

        var result = RecBuilder.Between(deliveries, receipts)
            .MatchOn(delivery => delivery.TrackingNo, receipt => receipt.Tracking)
                .And(delivery => delivery.Sku, receipt => receipt.Sku)
            .ThenMatchOn(delivery => delivery.PoNumber, receipt => receipt.Po)
                .And(delivery => delivery.Sku, receipt => receipt.Sku)
            .Compare(delivery => delivery.Cartons, receipt => receipt.CartonsReceived)
            .Compare(delivery => delivery.WeightKg, receipt => receipt.Kg, tolerance: 0.5m)
            .Run();

        Report.Print(result, delivery => $"{delivery.TrackingNo} {delivery.Sku}", receipt => receipt.ReceiptNo);
        Console.WriteLine();
    }
}
