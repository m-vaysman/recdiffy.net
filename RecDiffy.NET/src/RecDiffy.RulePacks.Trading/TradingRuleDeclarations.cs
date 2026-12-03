namespace RecDiffy.RulePacks.Trading;

internal static class TradingRuleDeclarations
{
    // The arguments each trading rule reads, as its registration in TradingRulePack and its class read them.
    // party.resolveAlias, price.dirtyToClean and cash.toPerspective rewrite the value their target already holds.
    public static RuleRegistry DeclareTradingRules(this RuleRegistry registry) => registry
        .Declare("party.resolveLei", RuleDeclaration.Scalars("from", "to"))
        .Declare("party.resolveAlias", RuleDeclaration.Scalars("from", "to").Rewriting)
        .Declare("side.resolve", RuleDeclaration.Scalars("code", "quantity", "invertWhen", "perspective", "asset"))
        .Declare("quantity.absolute", RuleDeclaration.Scalars("from", "to"))
        .Declare("price.from32nds", RuleDeclaration.Scalars("from", "to"))
        .Declare("price.dirtyToClean", RuleDeclaration.Scalars("to").Rewriting)
        .Declare("fees.inferFromNet", RuleDeclaration.Scalars("to", "cash"))
        .Declare("cash.toPerspective", RuleDeclaration.Scalars("to", "perspective", "invertWhen").Rewriting);
}
