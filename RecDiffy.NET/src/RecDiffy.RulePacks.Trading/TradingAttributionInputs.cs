namespace RecDiffy.RulePacks.Trading;

internal static class TradingAttributionInputs
{
    public static RuleRegistry DeclareTradingAttributionInputs(this RuleRegistry registry) => registry
        .DeclareAttributionInputs("trading.netCash", AttributionInputs.Of(
            terms: [TradeFields.Quantity, TradeFields.Price, TradeFields.Accrued, TradeFields.Fees],
            selectors: [TradeFields.AssetClass, TradeFields.Side]))
        .DeclareAttributionInputs("trading.proRataToQuantity", AttributionInputs.Of(terms: [TradeFields.Quantity], selectors: []));
}
