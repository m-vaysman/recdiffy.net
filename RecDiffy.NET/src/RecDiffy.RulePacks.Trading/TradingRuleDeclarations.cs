namespace RecDiffy.RulePacks.Trading;

internal static class TradingRuleDeclarations
{
    // The arguments each trading rule reads, as its registration in TradingRulePack and its class read them.
    // party.resolveAlias, price.dirtyToClean and cash.toPerspective rewrite the value their target already holds.
    // An argument a rule reads from the row's source cells and from the field of the same name is the column when the side
    // lists one, and otherwise the field. side.resolve reads its perspective only when the call gives invertWhen.
    public static RuleRegistry DeclareTradingRules(this RuleRegistry registry) => registry
        .Declare("party.resolveLei", RuleDeclaration.Scalars("from", "to").ColumnElseField("from").AsText("from").Writing(FieldType.Identifier))
        .Declare("party.resolveAlias", RuleDeclaration.Scalars("from", "to").Rewriting.ColumnElseField("from").AsText("from").Writing(FieldType.Identifier))
        .Declare("side.resolve", RuleDeclaration.Scalars("code", "quantity", "invertWhen", "perspective", "asset")
            .ColumnElseField("code", "quantity")
            .Reading(new SourceArgument("perspective", ReadTarget.ColumnElseField, Default: "Reporting_Perspective", OnlyWith: "invertWhen"))
            .Reading(new SourceArgument("asset", ReadTarget.Field, Default: TradeFields.AssetClass))
            .AsText("code", "perspective", "asset")
            .Writing(FieldType.Symbol))
        .Declare("quantity.absolute", RuleDeclaration.Scalars("from", "to").ColumnElseField("from").WritingNumber(NumberOrigin.Source))
        .Declare("price.from32nds", RuleDeclaration.Scalars("from", "to").ColumnElseField("from").AsText("from").WritingNumber(NumberOrigin.Source))
        .Declare("price.dirtyToClean", RuleDeclaration.Scalars("to").Rewriting.WritingNumber(NumberOrigin.Derived))
        .Declare("fees.inferFromNet", RuleDeclaration.Scalars("to", "cash").ReadingTextFields(TradeFields.Side, TradeFields.AssetClass).WritingNumber(NumberOrigin.Derived))
        .Declare("cash.toPerspective", RuleDeclaration.Scalars("to", "perspective", "invertWhen").Rewriting.ColumnElseField("perspective").AsText("perspective").WritingNumber(NumberOrigin.Derived));
}
