using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

public static class TradingRulePack
{
    public static RuleRegistry AddTo(RuleRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        return registry
            .RegisterWithSettings("party.resolveLei", RulePhase.Identify, ["from", "to"], SourcePartyLeiRule.Create)
            .RegisterWithSettings("party.resolveAlias", RulePhase.Identify, ["from", "to"], SourcePartyAliasRule.Create)
            .RegisterWithSettings("side.resolve", RulePhase.Derive, ["code", "quantity"], SourceSideResolveRule.Create)
            .RegisterWithSettings("quantity.absolute", RulePhase.Derive, ["from", "to"], SourceAbsoluteQuantityRule.Create)
            .RegisterWithSettings("price.from32nds", RulePhase.Parse, ["from", "to"], SourceFrom32ndsRule.Create)
            .Register("price.dirtyToClean", RulePhase.Derive, ["to"], (call, schema, midpoint) => new DirtyToCleanRule(call.Strings["to"], schema.Scale(call.Strings["to"]), midpoint))
            .RegisterWithSettings("fees.inferFromNet", RulePhase.Derive, ["to"], (call, schema, settings) => new EstablishedFeesFromNetRule(call.Strings["to"], schema.Scale(call.Strings["to"]), settings.Midpoint, SignedCash(call), settings.Columns is not null))
            .RegisterWithSettings("cash.toPerspective", RulePhase.Derive, ["to", "perspective", "invertWhen"], SourceCashToPerspectiveRule.Create)
            .DeclareTradingRules()
            .RegisterAttribution(new AcceptedTermsNetCashAttribution())
            .RegisterAttribution(new ProRataToQuantityAttribution())
            .DeclareTradingAttributionInputs();
    }

    // fees.inferFromNet reads unsigned cash unless the profile says "cash": "signed". Any other value is an error, not a default.
    private static bool SignedCash(RuleCall call) =>
        call.Strings.GetValueOrDefault("cash") switch
        {
            null or "unsigned" => false,
            "signed" => true,
            var other => throw new ProfileCompileException([new ProfileError("InvalidParameter", $"fees.inferFromNet cash must be \"signed\" or \"unsigned\", not \"{other}\".")]),
        };
}
