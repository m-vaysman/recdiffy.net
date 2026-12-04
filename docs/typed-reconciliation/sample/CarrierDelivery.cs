using RecDiffy;

// ---------- Logistics: carrier deliveries (API) vs dock receipts (warehouse database) ----------

public sealed record CarrierDelivery(string TrackingNo, string PoNumber, string Sku, int Cartons, decimal WeightKg, DateOnly DeliveredOn);
