using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;

#pragma warning disable CS0618 // The replaced rule is the base these tests compare the registered rule with.

namespace RecDiffy.Tests;

// Issue 73, fees.inferFromNet, one rule and one row at a time. In a format version 2 side the rule is built with the columns the
// side lists. An accrued that holds a number is read. A blank the source states and an accrued no rule wrote take the documented
// default: zero on an Equity or a Forward. Any other empty accrued is not established, and the fee is written as unknown for
// that reason. In format version 1 the registered rule equals the rule it replaced, cell by cell.
public class Issue73FeesFromNetRuleTests
{
    private static readonly RuleRegistry Registry = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static readonly FieldSchema Schema = new([new FieldDeclaration("Fees", FieldType.Decimal, FieldRole.Economic, 2)]);

    private static readonly EmptyReason[] Established = [EmptyReason.BlankInSource, EmptyReason.NeverWritten];

    private static readonly EmptyReason[] NotEstablished =
    [
        EmptyReason.ErasedByRule,
        EmptyReason.Unreadable,
        EmptyReason.ColumnAbsent,
        EmptyReason.ConditionUnknown,
        EmptyReason.MembersDisagree,
        EmptyReason.IncompleteSum,
        EmptyReason.Overflow,
    ];

    private static INormalizationRule Registered(bool formatTwo, string? cash = null)
    {
        ImmutableDictionary<string, string> strings = ImmutableDictionary<string, string>.Empty.WithComparers(StringComparer.Ordinal).Add("to", "Fees");
        var call = new RuleCall(
            "fees.inferFromNet",
            null,
            cash is null ? strings : strings.Add("cash", cash),
            ImmutableDictionary<string, IReadOnlyList<string>>.Empty,
            ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty);
        var settings = new RuleSettings(MidpointMode.ToEven, CultureInfo.InvariantCulture, StrictDateFormats: true)
        {
            RefuseBeyondScale = formatTwo,
            Columns = formatTwo ? new HashSet<string>(StringComparer.Ordinal) : null,
        };
        return Registry.TryGet("fees.inferFromNet", out var registration)
            ? registration.CreateWithSettings(call, Schema, settings)
            : throw new InvalidOperationException("fees.inferFromNet is not registered.");
    }

    private static RowContext Apply(INormalizationRule rule, RowContext row)
    {
        var next = row;
        rule.Apply(ref next);
        return next;
    }

    private static RowContext Start() => RowContext.Create("L1", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal));

    private static RowContext WithSymbol(RowContext row, string field, string? value)
    {
        if (value is null)
            return row;
        var (pool, id) = row.Pool.InternSymbol(value);
        return row.WithPool(pool).Write(field, CanonicalCell.FromInterned(FieldType.Symbol, id), "seed", null, value);
    }

    private static RowContext WithNumber(RowContext row, string field, decimal value) =>
        row.Write(field, CanonicalCell.FromDecimal(value), "seed", null, null);

    private static RowContext WithEmpty(RowContext row, string field, EmptyReason reason) =>
        row.Write(field, CanonicalCell.Null(FieldType.Decimal, reason), "seed", null, null);

    private static RowContext WithText(RowContext row, string field, string value) =>
        row.Write(field, CanonicalCell.FromText(value), "seed", null, value);

    // A trade of 100 units at 10.00 with net cash 1015.00, and the accrued the caller seeds.
    private static RowContext Trade(string? side, string? asset, Func<RowContext, RowContext> accrued) =>
        accrued(WithNumber(WithNumber(WithNumber(WithSymbol(WithSymbol(Start(), "Side", side), "AssetClass", asset), "Quantity", 100m), "Price", 10m), "NetCash", 1015m));

    private static Func<RowContext, RowContext> Accrued(decimal value) => row => WithNumber(row, "Accrued", value);

    private static Func<RowContext, RowContext> Accrued(EmptyReason reason) => row => WithEmpty(row, "Accrued", reason);

    private static Func<RowContext, RowContext> NoAccrued => row => row;

    private static void AssertFee(RowContext row, decimal expected)
    {
        Assert.False(row.IsNull("Fees"));
        Assert.Equal(expected, row.Values["Fees"].Number);
    }

    private static void AssertUnknown(RowContext row, EmptyReason reason)
    {
        Assert.True(row.IsNull("Fees"));
        Assert.Equal(reason, row.EmptyReasonOf("Fees"));
    }

    // The accrued is a number.

    [Theory]
    [InlineData("BUY", "Equity", 10)]
    [InlineData("PAY_FIXED", "Forward", 10)]
    [InlineData("SELL", "Equity", -10)]
    [InlineData("REC_FIXED", "Forward", -10)]
    [InlineData("BUY", "Bond", 1000)]
    [InlineData("SELL", "Bond", -1000)]
    public void An_accrued_that_holds_a_number_is_read_in_a_format_2_side(string side, string asset, int expected)
    {
        var row = Apply(Registered(formatTwo: true), Trade(side, asset, Accrued(5m)));

        AssertFee(row, expected);
    }

    // The accrued is a blank the source states, or no rule wrote it: the documented default.

    [Theory]
    [InlineData(EmptyReason.BlankInSource, "BUY", "Equity", 15)]
    [InlineData(EmptyReason.BlankInSource, "BUY", "Forward", 15)]
    [InlineData(EmptyReason.BlankInSource, "SELL", "Equity", -15)]
    [InlineData(EmptyReason.BlankInSource, "PAY_FIXED", "Equity", 15)]
    [InlineData(EmptyReason.BlankInSource, "REC_FIXED", "Forward", -15)]
    [InlineData(EmptyReason.NeverWritten, "BUY", "Equity", 15)]
    [InlineData(EmptyReason.NeverWritten, "SELL", "Forward", -15)]
    public void A_blank_the_source_states_and_an_accrued_no_rule_wrote_are_zero_on_an_equity_or_a_forward(EmptyReason reason, string side, string asset, int expected)
    {
        var row = Apply(Registered(formatTwo: true), Trade(side, asset, Accrued(reason)));

        AssertFee(row, expected);
    }

    [Theory]
    [InlineData("BUY", "Equity", 15)]
    [InlineData("SELL", "Forward", -15)]
    public void An_accrued_that_the_row_does_not_hold_at_all_is_zero_on_an_equity_or_a_forward(string side, string asset, int expected)
    {
        var row = Apply(Registered(formatTwo: true), Trade(side, asset, NoAccrued));

        AssertFee(row, expected);
    }

    [Theory]
    [InlineData(EmptyReason.BlankInSource, "Bond")]
    [InlineData(EmptyReason.BlankInSource, "Swap")]
    [InlineData(EmptyReason.BlankInSource, "Corporate")]
    [InlineData(EmptyReason.NeverWritten, "Bond")]
    [InlineData(EmptyReason.NeverWritten, "Swap")]
    public void An_accrued_that_is_blank_has_no_default_on_any_other_asset_class_and_the_fee_stays_unknown(EmptyReason reason, string asset)
    {
        var row = Apply(Registered(formatTwo: true), Trade("BUY", asset, Accrued(reason)));

        AssertUnknown(row, EmptyReason.ErasedByRule);
    }

    // The accrued was written and could not be established: never zero, and the reason the field holds is the reason the fee holds.

    [Theory]
    [InlineData(EmptyReason.ErasedByRule)]
    [InlineData(EmptyReason.Unreadable)]
    [InlineData(EmptyReason.ColumnAbsent)]
    [InlineData(EmptyReason.ConditionUnknown)]
    [InlineData(EmptyReason.MembersDisagree)]
    [InlineData(EmptyReason.IncompleteSum)]
    [InlineData(EmptyReason.Overflow)]
    public void An_accrued_that_could_not_be_established_makes_the_fee_unknown_for_that_reason_on_every_asset_class_and_side(EmptyReason reason)
    {
        string[] sides = ["BUY", "SELL", "PAY_FIXED", "REC_FIXED"];
        string[] assets = ["Equity", "Forward", "Bond"];

        var rows = (from side in sides from asset in assets select Apply(Registered(formatTwo: true), Trade(side, asset, Accrued(reason)))).ToArray();

        Assert.All(rows, row => AssertUnknown(row, reason));
    }

    [Fact]
    public void An_accrued_cell_that_is_not_a_number_is_not_zero_on_an_equity()
    {
        var row = Apply(Registered(formatTwo: true), Trade("BUY", "Equity", row => WithText(row, "Accrued", "five")));

        AssertUnknown(row, EmptyReason.Unreadable);
    }

    [Fact]
    public void An_unknown_accrued_is_not_a_quarantine()
    {
        var row = Apply(Registered(formatTwo: true), Trade("BUY", "Equity", Accrued(EmptyReason.ConditionUnknown)));

        Assert.Empty(row.Diagnostics);
    }

    // The accrued is not what stops the fee: it stays unknown as it always did, and the reason is the rule's.

    [Theory]
    [InlineData(null, "Equity")]
    [InlineData("X", "Equity")]
    [InlineData("BUY", null)]
    [InlineData("BUY", "Unknown")]
    public void A_side_or_an_asset_class_that_gives_no_fee_leaves_it_unknown_whatever_the_accrued_is(string? side, string? asset)
    {
        EmptyReason[] reasons = [.. Established, .. NotEstablished];

        var rows = reasons.Select(reason => Apply(Registered(formatTwo: true), Trade(side, asset, Accrued(reason)))).ToArray();

        Assert.All(rows, row => AssertUnknown(row, EmptyReason.ErasedByRule));
    }

    [Theory]
    [InlineData("Quantity")]
    [InlineData("Price")]
    [InlineData("NetCash")]
    public void An_input_other_than_the_accrued_that_holds_nothing_leaves_the_fee_unknown_in_every_empty_reason(string field)
    {
        EmptyReason[] reasons = [.. Established, .. NotEstablished];

        var rows = reasons.Select(reason => Apply(Registered(formatTwo: true), WithEmpty(Trade("BUY", "Equity", Accrued(5m)), field, reason))).ToArray();

        Assert.All(rows, row => AssertUnknown(row, EmptyReason.ErasedByRule));
    }

    [Fact]
    public void A_fee_a_row_already_holds_is_replaced_by_the_unknown_when_the_accrued_is_not_established()
    {
        var row = Apply(Registered(formatTwo: true), WithNumber(Trade("BUY", "Equity", Accrued(EmptyReason.ConditionUnknown)), "Fees", 99m));

        AssertUnknown(row, EmptyReason.ConditionUnknown);
    }

    [Fact]
    public void Signed_cash_reverses_the_sign_of_the_net_for_a_buy()
    {
        var row = Apply(Registered(formatTwo: true, "signed"), WithNumber(Trade("BUY", "Equity", Accrued(5m)), "NetCash", -1015m));

        AssertFee(row, 10m);
    }

    // Format version 1: the registered rule equals the rule it replaced, over a grid of rows.

    private static IEnumerable<(string Label, RowContext Row)> Grid()
    {
        string?[] sides = [null, "BUY", "SELL", "PAY_FIXED", "REC_FIXED", "X"];
        string?[] assets = [null, "Bond", "Equity", "Forward", "Swap", "Corporate"];
        Func<RowContext, RowContext>[] accrueds =
        [
            NoAccrued,
            Accrued(5m),
            Accrued(0m),
            Accrued(-2.5m),
            .. Established.Concat(NotEstablished).Select(reason => Accrued(reason)),
            row => WithText(row, "Accrued", "five"),
        ];
        decimal?[] quantities = [null, 100m, -100m, 0m, 79228162514264337593543950335m];
        decimal?[] prices = [null, 10m, 0.5m, 99.03125m];
        decimal?[] nets = [null, 1015m, -1015m, 0m, 79228162514264337593543950335m];
        return from side in sides
               from asset in assets
               from accrued in accrueds.Select((accrued, index) => (accrued, index))
               from quantity in quantities
               from price in prices
               from net in nets
               select (
                   side + " | " + asset + " | accrued " + accrued.index + " | " + quantity + " | " + price + " | " + net,
                   Seeded(WithSymbol(WithSymbol(Start(), "Side", side), "AssetClass", asset), accrued.accrued, quantity, price, net));
    }

    private static RowContext Seeded(RowContext row, Func<RowContext, RowContext> accrued, decimal? quantity, decimal? price, decimal? net) =>
        accrued(Optional(Optional(Optional(row, "Quantity", quantity), "Price", price), "NetCash", net));

    private static RowContext Optional(RowContext row, string field, decimal? value) =>
        value is { } number ? WithNumber(row, field, number) : row;

    private static string Describe(RowContext row) =>
        string.Join("; ", row.Values.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair =>
            pair.Key + "=" + pair.Value.Type + "/" + pair.Value.IsNull + "/" + pair.Value.Number.ToString(CultureInfo.InvariantCulture) + "/" + row.Display(pair.Key) + "/" + row.EmptyReasonOf(pair.Key)))
        + " | " + string.Join("; ", row.Diagnostics.Select(diagnostic => diagnostic.Code + "/" + diagnostic.Severity + "/" + diagnostic.RuleId + "/" + diagnostic.Field + "/" + diagnostic.RawText))
        + " | " + string.Join("; ", row.Traces.Select(trace => trace.RuleId + "/" + trace.Field + "/" + trace.Raw + "/" + trace.Canonical));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fees_infer_from_net_in_format_1_equals_the_rule_it_replaced(bool signedCash)
    {
        var differences = Grid()
            .Select(entry => (entry.Label, Replaced: Describe(Apply(new InferFeesFromNetRule("Fees", 2, MidpointMode.ToEven, signedCash), entry.Row)), Current: Describe(Apply(Registered(formatTwo: false, signedCash ? "signed" : null), entry.Row))))
            .Where(pair => string.Equals(pair.Replaced, pair.Current, StringComparison.Ordinal) is false)
            .Select(pair => "[" + pair.Label + "] replaced: " + pair.Replaced + " current: " + pair.Current)
            .Take(10)
            .ToArray();

        Assert.Empty(differences);
    }

    // The format 2 rule differs from the rule it replaced only where an accrued that no rule could establish stood in as zero.
    [Fact]
    public void Fees_infer_from_net_in_format_2_differs_from_the_rule_it_replaced_only_where_the_accrued_is_not_established()
    {
        var differences = Grid()
            .Select(entry => (entry.Label, entry.Row, Replaced: Describe(Apply(new InferFeesFromNetRule("Fees", 2, MidpointMode.ToEven, false), entry.Row)), Current: Describe(Apply(Registered(formatTwo: true), entry.Row))))
            .Where(item => string.Equals(item.Replaced, item.Current, StringComparison.Ordinal) is false)
            .ToArray();

        Assert.NotEmpty(differences);
        Assert.All(differences, item =>
        {
            Assert.True(item.Row.IsNull("Accrued") is false || item.Row.EmptyReasonOf("Accrued") is not (EmptyReason.BlankInSource or EmptyReason.NeverWritten), item.Label);
            Assert.Contains("Fees=Decimal/True/", item.Current, StringComparison.Ordinal);
        });
    }
}
