using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Rules;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// Issue 73, the two registered rules that read a field and were checked against the rule of the second review: price.dirtyToClean
// and date.parse with formatBy. Each is built as a format version 2 side builds it, and each is run over every reason a field can
// hold nothing. Neither turns a field that is not established into a number or a date: a dirty price that cannot be cleaned is
// quarantined, a price that holds nothing stays as it is, and a date the format of which is not known is quarantined.
public class Issue73FieldInputRuleTests
{
    private static readonly RuleRegistry Registry = TradingRulePack.AddTo(RuleRegistry.CreateCore());

    private static readonly EmptyReason[] AllEmpty =
    [
        EmptyReason.BlankInSource,
        EmptyReason.NeverWritten,
        EmptyReason.ErasedByRule,
        EmptyReason.Unreadable,
        EmptyReason.ColumnAbsent,
        EmptyReason.ConditionUnknown,
        EmptyReason.MembersDisagree,
        EmptyReason.IncompleteSum,
        EmptyReason.Overflow,
    ];

    private static readonly FieldSchema Schema = new([new FieldDeclaration("Price", FieldType.Decimal, FieldRole.Economic, 2)]);

    private static INormalizationRule Build(string ruleId, params (string Name, string Value)[] strings)
    {
        var call = new RuleCall(
            ruleId,
            null,
            strings.ToImmutableDictionary(pair => pair.Name, pair => pair.Value, StringComparer.Ordinal),
            ImmutableDictionary<string, IReadOnlyList<string>>.Empty.Add("formats", ["dd/MM/yyyy"]),
            ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty);
        var settings = new RuleSettings(MidpointMode.ToEven, CultureInfo.InvariantCulture, StrictDateFormats: true) { RefuseBeyondScale = true, Columns = new HashSet<string>(StringComparer.Ordinal) };
        return Registry.TryGet(ruleId, out var registration)
            ? registration.CreateWithSettings(call, Schema, settings)
            : throw new InvalidOperationException(ruleId + " is not registered.");
    }

    private static RowContext Apply(INormalizationRule rule, RowContext row)
    {
        var next = row;
        rule.Apply(ref next);
        return next;
    }

    private static RowContext Start(params (string Column, object? Value)[] cells) =>
        RowContext.Create("L1", Side.Left, cells.ToDictionary(cell => cell.Column, cell => cell.Value, StringComparer.Ordinal)) with
        {
            Reference = ReferenceDataSet.Create(
                "parties",
                new DateOnly(2025, 1, 1),
                "parties",
                ImmutableDictionary<string, string>.Empty,
                ImmutableDictionary<string, string>.Empty,
                ImmutableDictionary<string, string>.Empty.Add("ACME", "dd/MM/yyyy")),
        };

    private static RowContext WithNumber(RowContext row, string field, decimal value) =>
        row.Write(field, CanonicalCell.FromDecimal(value), "seed", null, null);

    private static RowContext WithEmpty(RowContext row, string field, FieldType type, EmptyReason reason) =>
        row.Write(field, CanonicalCell.Null(type, reason), "seed", null, null);

    private static RowContext WithSymbol(RowContext row, string field, string value)
    {
        var (pool, id) = row.Pool.InternSymbol(value);
        return row.WithPool(pool).Write(field, CanonicalCell.FromInterned(FieldType.Symbol, id), "seed", null, value);
    }

    private static RowContext Dirty(Func<RowContext, RowContext> accrued, Func<RowContext, RowContext> quantity) =>
        quantity(accrued(WithNumber(Start(), "Price", 100m)));

    private static string[] Codes(RowContext row) => [.. row.Diagnostics.Select(diagnostic => diagnostic.Code)];

    private static INormalizationRule Clean => Build("price.dirtyToClean", ("to", "Price"));

    // price.dirtyToClean

    [Fact]
    public void A_dirty_price_with_an_accrued_and_a_quantity_is_cleaned()
    {
        var row = Apply(Clean, Dirty(a => WithNumber(a, "Accrued", 2m), q => WithNumber(q, "Quantity", 200m)));

        Assert.Equal(99m, row.Values["Price"].Number);
        Assert.Empty(row.Diagnostics);
    }

    [Theory]
    [InlineData(EmptyReason.BlankInSource)]
    [InlineData(EmptyReason.NeverWritten)]
    [InlineData(EmptyReason.ErasedByRule)]
    [InlineData(EmptyReason.Unreadable)]
    [InlineData(EmptyReason.ColumnAbsent)]
    [InlineData(EmptyReason.ConditionUnknown)]
    [InlineData(EmptyReason.MembersDisagree)]
    [InlineData(EmptyReason.IncompleteSum)]
    [InlineData(EmptyReason.Overflow)]
    public void An_accrued_that_holds_nothing_for_any_reason_is_not_zero_and_the_dirty_price_is_quarantined(EmptyReason reason)
    {
        var row = Apply(Clean, Dirty(a => WithEmpty(a, "Accrued", FieldType.Decimal, reason), q => WithNumber(q, "Quantity", 200m)));

        Assert.True(row.IsNull("Price"));
        Assert.Equal(["PriceParse"], Codes(row), StringComparer.Ordinal);
    }

    [Theory]
    [InlineData(EmptyReason.BlankInSource)]
    [InlineData(EmptyReason.NeverWritten)]
    [InlineData(EmptyReason.ErasedByRule)]
    [InlineData(EmptyReason.Unreadable)]
    [InlineData(EmptyReason.ColumnAbsent)]
    [InlineData(EmptyReason.ConditionUnknown)]
    [InlineData(EmptyReason.MembersDisagree)]
    [InlineData(EmptyReason.IncompleteSum)]
    [InlineData(EmptyReason.Overflow)]
    public void A_quantity_that_holds_nothing_for_any_reason_quarantines_the_dirty_price(EmptyReason reason)
    {
        var row = Apply(Clean, Dirty(a => WithNumber(a, "Accrued", 2m), q => WithEmpty(q, "Quantity", FieldType.Decimal, reason)));

        Assert.True(row.IsNull("Price"));
        Assert.Equal(["PriceParse"], Codes(row), StringComparer.Ordinal);
    }

    [Fact]
    public void A_quantity_of_zero_quarantines_the_dirty_price()
    {
        var row = Apply(Clean, Dirty(a => WithNumber(a, "Accrued", 2m), q => WithNumber(q, "Quantity", 0m)));

        Assert.Equal(["PriceParse"], Codes(row), StringComparer.Ordinal);
    }

    [Theory]
    [InlineData(EmptyReason.BlankInSource)]
    [InlineData(EmptyReason.NeverWritten)]
    [InlineData(EmptyReason.ErasedByRule)]
    [InlineData(EmptyReason.Unreadable)]
    [InlineData(EmptyReason.ColumnAbsent)]
    [InlineData(EmptyReason.ConditionUnknown)]
    [InlineData(EmptyReason.MembersDisagree)]
    [InlineData(EmptyReason.IncompleteSum)]
    [InlineData(EmptyReason.Overflow)]
    public void A_price_that_holds_nothing_stays_as_it_is_with_its_own_reason_and_nothing_is_cleaned(EmptyReason reason)
    {
        var start = WithNumber(WithNumber(WithEmpty(Start(), "Price", FieldType.Decimal, reason), "Accrued", 2m), "Quantity", 200m);

        var row = Apply(Clean, start);

        Assert.True(row.IsNull("Price"));
        Assert.Equal(reason, row.EmptyReasonOf("Price"));
        Assert.Empty(row.Diagnostics);
    }

    // date.parse with formatBy

    private static INormalizationRule ByParty => Build("date.parse", ("from", "D"), ("to", "TradeDate"), ("formatBy", "Party"));

    [Fact]
    public void A_text_date_is_read_in_the_format_of_the_party_the_field_holds()
    {
        var row = Apply(ByParty, WithSymbol(Start(("D", "31/12/2025")), "Party", "ACME"));

        Assert.Equal("2025-12-31", row.Display("TradeDate"));
    }

    [Theory]
    [InlineData(EmptyReason.BlankInSource)]
    [InlineData(EmptyReason.NeverWritten)]
    [InlineData(EmptyReason.ErasedByRule)]
    [InlineData(EmptyReason.Unreadable)]
    [InlineData(EmptyReason.ColumnAbsent)]
    [InlineData(EmptyReason.ConditionUnknown)]
    [InlineData(EmptyReason.MembersDisagree)]
    [InlineData(EmptyReason.IncompleteSum)]
    [InlineData(EmptyReason.Overflow)]
    public void A_text_date_whose_party_holds_nothing_for_any_reason_is_quarantined_and_is_not_read_in_a_default_format(EmptyReason reason)
    {
        var row = Apply(ByParty, WithEmpty(Start(("D", "31/12/2025")), "Party", FieldType.Symbol, reason));

        Assert.True(row.IsNull("TradeDate"));
        Assert.Equal(["DateParse"], Codes(row), StringComparer.Ordinal);
    }

    [Fact]
    public void A_text_date_whose_party_has_no_format_is_quarantined()
    {
        var row = Apply(ByParty, WithSymbol(Start(("D", "31/12/2025")), "Party", "OTHER"));

        Assert.Equal(["DateParse"], Codes(row), StringComparer.Ordinal);
    }

    // A cell the source typed as a date needs no format, so a party that is not established does not stop it.
    [Fact]
    public void A_date_the_source_typed_is_read_whatever_the_party_holds()
    {
        var row = Apply(ByParty, WithEmpty(Start(("D", new DateOnly(2025, 12, 31))), "Party", FieldType.Symbol, EmptyReason.ConditionUnknown));

        Assert.Equal("2025-12-31", row.Display("TradeDate"));
    }

    // A blank the source states is a blank date whatever the party holds.
    [Fact]
    public void A_blank_date_is_blank_whatever_the_party_holds()
    {
        var row = Apply(ByParty, WithEmpty(Start(("D", null)), "Party", FieldType.Symbol, EmptyReason.ConditionUnknown));

        Assert.True(row.IsNull("TradeDate"));
        Assert.Equal(EmptyReason.BlankInSource, row.EmptyReasonOf("TradeDate"));
        Assert.Empty(row.Diagnostics);
    }
}
