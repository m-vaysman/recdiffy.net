using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

// fees.inferFromNet with the arithmetic of InferFeesFromNetRule (product issue 73). In a format version 2 profile an accrued that no rule
// could establish is not zero on an Equity or a Forward: only a blank the source states, or a field no rule wrote, takes the default.
internal sealed class EstablishedFeesFromNetRule(string to, int scale, MidpointMode midpoint, bool signedCash, bool establishesAccrued) : INormalizationRule
{
    public string RuleId => "fees.inferFromNet";

    public RulePhase Phase => RulePhase.Derive;

    public IReadOnlyList<FieldId> Reads { get; } =
    [
        new(TradeFields.Side),
        new(TradeFields.AssetClass),
        new(TradeFields.Quantity),
        new(TradeFields.Price),
        new(TradeFields.Accrued),
        new(TradeFields.NetCash),
    ];

    public IReadOnlyList<FieldId> Writes => [new(to)];

    public void Apply(ref RowContext row) =>
        row = Fees(row) switch
        {
            Fee.Known known => Write(row, Rounding.Round(known.Amount, scale, midpoint)),
            Fee.Unestablished unestablished => row.Write(to, CanonicalCell.Null(FieldType.Decimal, unestablished.Why), RuleId, row.Display(TradeFields.NetCash), null),
            _ => row.Write(to, CanonicalCell.Null(FieldType.Decimal, EmptyReason.ErasedByRule), RuleId, row.Display(TradeFields.NetCash), null),
        };

    private Fee Fees(RowContext row) =>
        (row.Display(TradeFields.Side), Principal(row), Accrued(row), DecimalCells.Of(row, TradeFields.NetCash)) switch
        {
            ("BUY" or "PAY_FIXED", { } principal, { Amount: { } accrued }, { } net) =>
                Fee.Of(CheckedDecimal.Subtract(CheckedDecimal.Subtract(signedCash ? 0m - net : net, principal), accrued)),
            ("SELL" or "REC_FIXED", { } principal, { Amount: { } accrued }, { } net) =>
                Fee.Of(CheckedDecimal.Subtract(CheckedDecimal.Add(principal, accrued), net)),
            ("BUY" or "PAY_FIXED" or "SELL" or "REC_FIXED", { }, { Unestablished: { } why }, { }) => new Fee.Unestablished(why),
            _ => Fee.None,
        };

    // Dividing the price by 100 is exact, and keeps a large quantity from overflowing before it is scaled down.
    private decimal? Principal(RowContext row) =>
        (DecimalCells.Of(row, TradeFields.Quantity) is { } quantity ? decimal.Abs(quantity) : (decimal?)null, DecimalCells.Of(row, TradeFields.Price), row.Display(TradeFields.AssetClass)) switch
        {
            ({ } face, { } price, "Bond") => CheckedDecimal.Multiply(face, price / 100m) is { } gross ? Rounding.Round(gross, 2, midpoint) : null,
            ({ } face, { } price, "Equity" or "Forward") => CheckedDecimal.Multiply(face, price) is { } gross ? Rounding.Round(gross, 2, midpoint) : null,
            _ => null,
        };

    private Accrual Accrued(RowContext row) =>
        (DecimalCells.Of(row, TradeFields.Accrued), establishesAccrued, row.EmptyReasonOf(TradeFields.Accrued)) switch
        {
            ({ } amount, _, _) => new Accrual(amount, null),
            (null, false, _) or (null, true, EmptyReason.BlankInSource or EmptyReason.NeverWritten) => Documented(row),
            (null, true, EmptyReason.NotEmpty) => new Accrual(null, EmptyReason.Unreadable),
            (null, true, var why) => new Accrual(null, why),
        };

    private static Accrual Documented(RowContext row) =>
        row.Display(TradeFields.AssetClass) is "Equity" or "Forward" ? new Accrual(0m, null) : new Accrual(null, null);

    private RowContext Write(RowContext row, decimal fees) =>
        row.Write(to, CanonicalCell.FromDecimal(fees), RuleId, row.Display(TradeFields.NetCash), fees.ToString(CultureInfo.InvariantCulture));

    // An accrued is a number, absent (no default applies), or not established for a reason.
    private readonly record struct Accrual(decimal? Amount, EmptyReason? Unestablished);

    private abstract record Fee
    {
        public static Fee None { get; } = new Absent();

        public static Fee Of(decimal? amount) => amount is { } value ? new Known(value) : None;

        public sealed record Known(decimal Amount) : Fee;

        public sealed record Unestablished(EmptyReason Why) : Fee;

        private sealed record Absent : Fee;
    }
}
