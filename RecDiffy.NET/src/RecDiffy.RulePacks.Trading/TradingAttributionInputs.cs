namespace RecDiffy.RulePacks.Trading;

internal static class TradingAttributionInputs
{
    // What each trading attribution reads, as its class reads it. trading.netCash prices principal from Quantity and Price, adds
    // Accrued and Fees, and takes its formula from AssetClass and the sign of its fee from Side. trading.proRataToQuantity scales
    // the field it explains by Quantity.
    public static RuleRegistry DeclareTradingAttributionInputs(this RuleRegistry registry) => registry
        .DeclareAttributionInputs("trading.netCash", AttributionInputs.Of(
            terms: [TradeFields.Quantity, TradeFields.Price, TradeFields.Accrued, TradeFields.Fees],
            selectors: [TradeFields.AssetClass, TradeFields.Side]))
        .DeclareAttributionInputs("trading.proRataToQuantity", AttributionInputs.Of(terms: [TradeFields.Quantity], selectors: []));
}
