using RecDiffy;

public sealed record DockReceipt(string ReceiptNo, string? Tracking, string Po, string Sku, int CartonsReceived, decimal Kg, DateTime ReceivedAt);
