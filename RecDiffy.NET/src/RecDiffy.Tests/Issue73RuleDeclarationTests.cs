using RecDiffy.RulePacks.Trading;
using RecDiffy.Rules;

namespace RecDiffy.Tests;

// Issue 73, what a rule and an attribution state about what they read and write. Each argument that names a read says whether
// the name is a source column, a declared field, or the column when the side lists one and otherwise the field. Each rule
// says the type it writes, and a rule that writes a number says whether it reads the number or derives it.
public class Issue73RuleDeclarationTests
{
    private static readonly RuleRegistry Registry = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static string Sources(RuleDeclaration declaration) =>
        string.Join("; ", declaration.Sources.Select(source =>
            $"{source.Name}={source.Target}{(source.Default is null ? "" : " default " + source.Default)}{(source.OnlyWith is null ? "" : " with " + source.OnlyWith)}"));

    private static string Writes(RuleDeclaration declaration) =>
        $"{string.Join("/", declaration.Writes)}:{declaration.Number?.ToString() ?? "-"}";

    [Theory]
    [InlineData("decimal.parse", "from=Column", "Decimal:Source")]
    [InlineData("decimal.scale", "from=Column", "Decimal:Source")]
    [InlineData("date.parse", "from=Column; formatBy=Field", "Date:-")]
    [InlineData("symbol.map", "from=Column", "Symbol:-")]
    [InlineData("identifier.map", "from=Column", "Identifier:-")]
    [InlineData("text.copy", "from=Column", "Text:-")]
    [InlineData("text.regex", "from=Column", "Symbol/Text:-")]
    [InlineData("required.present", "fields=Field", ":-")]
    [InlineData("party.resolveLei", "from=ColumnElseField", "Identifier:-")]
    [InlineData("party.resolveAlias", "from=ColumnElseField", "Identifier:-")]
    [InlineData("side.resolve", "code=ColumnElseField; quantity=ColumnElseField; perspective=ColumnElseField default Reporting_Perspective with invertWhen; asset=Field default AssetClass", "Symbol:-")]
    [InlineData("quantity.absolute", "from=ColumnElseField", "Decimal:Source")]
    [InlineData("price.from32nds", "from=ColumnElseField", "Decimal:Source")]
    [InlineData("price.dirtyToClean", "", "Decimal:Derived")]
    [InlineData("fees.inferFromNet", "", "Decimal:Derived")]
    [InlineData("cash.toPerspective", "perspective=ColumnElseField", "Decimal:Derived")]
    public void A_shipped_rule_states_what_each_argument_names_and_what_it_writes(string ruleId, string sources, string writes)
    {
        Assert.True(Registry.TryGet(ruleId, out var registration));
        var declaration = Assert.IsType<RuleDeclaration>(registration.Declaration);

        Assert.Equal(sources, Sources(declaration));
        Assert.Equal(writes, Writes(declaration));
    }

    [Fact]
    public void Every_shipped_rule_has_a_declaration_this_test_covers()
    {
        var covered = typeof(Issue73RuleDeclarationTests)
            .GetMethod(nameof(A_shipped_rule_states_what_each_argument_names_and_what_it_writes))!
            .GetCustomAttributesData()
            .Where(attribute => attribute.AttributeType == typeof(InlineDataAttribute))
            .Select(attribute => (string)((IReadOnlyList<System.Reflection.CustomAttributeTypedArgument>)attribute.ConstructorArguments[0].Value!)[0].Value!)
            .Order(StringComparer.Ordinal);

        Assert.Equal(Registry.Normalization.Keys.Order(StringComparer.Ordinal), covered);
        Assert.All(Registry.Normalization.Values, registration => Assert.NotNull(registration.Declaration));
    }

    [Fact]
    public void An_argument_that_names_a_read_is_an_argument_the_rule_declares()
    {
        var error = Assert.Throws<ArgumentException>(() => RuleDeclaration.Scalars("from", "to").Column("source"));

        Assert.Contains("'source'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_trading_attributions_state_their_terms_and_their_selectors()
    {
        var netCash = Registry.Attributions.InputsOf("trading.netCash");
        var proRata = Registry.Attributions.InputsOf("trading.proRataToQuantity");

        Assert.Equal(["Quantity", "Price", "Accrued", "Fees"], netCash!.Terms, StringComparer.Ordinal);
        Assert.Equal(["AssetClass", "Side"], netCash.Selectors, StringComparer.Ordinal);
        Assert.Equal(["Quantity"], proRata!.Terms, StringComparer.Ordinal);
        Assert.Empty(proRata.Selectors);
        Assert.Null(Registry.Attributions.InputsOf("no.such.attribution"));
        Assert.Null(Registry.Attributions.InputsOf(null));
    }

    [Fact]
    public void Declaring_inputs_keeps_the_registered_attribution_and_needs_one()
    {
        Assert.IsType<AcceptedTermsNetCashAttribution>(Registry.Attributions.Find("trading.netCash"));
        Assert.IsType<ProRataToQuantityAttribution>(Registry.Attributions.Find("trading.proRataToQuantity"));
        Assert.Throws<ArgumentException>(() => RuleRegistry.CreateCore().DeclareAttributionInputs("trading.netCash", AttributionInputs.Of(["Quantity"], [])));
    }
}
