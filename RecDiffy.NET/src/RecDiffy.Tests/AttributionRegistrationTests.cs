using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

public class AttributionRegistrationTests
{
    private static readonly RuleRegistry Trading = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    [Fact]
    public void The_trading_pack_registers_trading_netCash_to_AcceptedTermsNetCashAttribution() =>
        Assert.IsType<AcceptedTermsNetCashAttribution>(Trading.Attributions.Find("trading.netCash"));

    [Fact]
    public void The_trading_pack_registers_trading_proRataToQuantity_to_ProRataToQuantityAttribution() =>
        Assert.IsType<ProRataToQuantityAttribution>(Trading.Attributions.Find("trading.proRataToQuantity"));

    [Fact]
    public void The_core_registers_no_attribution()
    {
        var core = RuleRegistry.CreateCore();

        Assert.Null(core.Attributions.Find("trading.netCash"));
        Assert.Null(core.Attributions.Find("trading.proRataToQuantity"));
    }

    [Fact]
    public void A_missing_name_finds_nothing() =>
        Assert.Null(Trading.Attributions.Find(null));

    [Fact]
    public void Registering_returns_a_new_registry_and_leaves_the_original_without_it()
    {
        var core = RuleRegistry.CreateCore();

#pragma warning disable CS0618 // DomainNetCashAttribution is replaced by AcceptedTermsNetCashAttribution (issue 73). This test keeps checking registration with the type it was written for.
        var extended = core.RegisterAttribution(new DomainNetCashAttribution());

        Assert.Null(core.Attributions.Find("trading.netCash"));
        Assert.IsType<DomainNetCashAttribution>(extended.Attributions.Find("trading.netCash"));
#pragma warning restore CS0618
    }

    [Fact]
    public void A_name_cannot_be_registered_twice() =>
#pragma warning disable CS0618 // DomainNetCashAttribution is replaced by AcceptedTermsNetCashAttribution (issue 73). This test keeps checking registration with the type it was written for.
        Assert.Throws<ArgumentException>(() => Trading.RegisterAttribution(new DomainNetCashAttribution()));
#pragma warning restore CS0618

    [Fact]
    public void A_null_attribution_is_rejected() =>
        Assert.Throws<ArgumentNullException>(() => RuleRegistry.CreateCore().RegisterAttribution(null!));

    [Fact]
    public void Net_cash_needs_Quantity_and_Price_and_is_finished_last()
    {
        var attribution = Trading.Attributions.Find("trading.netCash")!;

        Assert.Equal(["Quantity", "Price"], attribution.Roots, StringComparer.Ordinal);
        Assert.Equal(AttributionStage.Finished, attribution.Stage);
    }

    [Fact]
    public void Pro_rata_needs_Quantity_and_is_finished_from_measured_outcomes()
    {
        var attribution = Trading.Attributions.Find("trading.proRataToQuantity")!;

        Assert.Equal(["Quantity"], attribution.Roots, StringComparer.Ordinal);
        Assert.Equal(AttributionStage.Measured, attribution.Stage);
    }
}
