using System.Collections.Immutable;
using RecDiffy.Results;

namespace RecDiffy.RulePacks.Trading;

internal sealed class AcceptedTermsNetCashAttribution : IAttribution, IFormatOneAttribution
{
    private static readonly string[] NetCashRoots = ["Quantity", "Price", "Accrued", "Fees"];

#pragma warning disable CS0618 // A format version 1 profile keeps the explanation the replaced attribution gave, and the read contract only takes it away.
    private static readonly DomainNetCashAttribution Released = new();
#pragma warning restore CS0618

    public string Name => "trading.netCash";

    public IAttribution FormatOne => Released;

    public ImmutableArray<string> Roots { get; } = ["Quantity", "Price"];

    public AttributionStage Stage => AttributionStage.Finished;

    public bool Explains(RowContext left, RowContext right, FieldDeclaration field, decimal delta, MidpointMode midpoint)
    {
        if (left.IsNull(field.Name) || right.IsNull(field.Name) || SharedAsset(left, right) is not { } asset)
            return false;
        if (Term(left, right, "Quantity") is not { } quantity || Term(left, right, "Price") is not { } price
            || Term(left, right, "Accrued") is not { } accrued || Term(left, right, "Fees") is not { } fees)
            return false;
        if (FeeSign(left, right, fees.Left == fees.Right) is not { } sign)
            return false;
        var principal = CheckedDecimal.Subtract(Principal(quantity.Right, price.Right, asset, midpoint), Principal(quantity.Left, price.Left, asset, midpoint));
        var withAccrued = CheckedDecimal.Subtract(CheckedDecimal.Add(principal, accrued.Right), accrued.Left);
        var expected = CheckedDecimal.Add(withAccrued, CheckedDecimal.Multiply(sign, CheckedDecimal.Subtract(fees.Right, fees.Left)));
        return expected is { } value && Rounding.Round(value, 2, midpoint) == Rounding.Round(delta, 2, midpoint);
    }

    public FieldOutcome Outcome(RootOutcomes roots) =>
        NetCashRoots.Select(field => roots.Moved(field) ? roots.Of(field) : FieldOutcome.Exact).ToArray() switch
        {
            var outcomes when outcomes.Contains(FieldOutcome.Break) => FieldOutcome.Break,
            var outcomes when outcomes.Contains(FieldOutcome.WithinTolerance) => FieldOutcome.WithinTolerance,
            _ => FieldOutcome.Break,
        };

    public ImmutableArray<string> AttributedTo(RootOutcomes roots) => [.. NetCashRoots.Where(roots.Moved)];

    private static (decimal Left, decimal Right)? Term(RowContext left, RowContext right, string field) =>
        (Amount(left, field), Amount(right, field)) switch
        {
            ({ } leftAmount, { } rightAmount) => (leftAmount, rightAmount),
            _ => null,
        };

    private static decimal? Amount(RowContext row, string field) =>
        (row.EmptyReasonOf(field), row.Values.GetValueOrDefault(field)) switch
        {
            (EmptyReason.BlankInSource, _) => 0m,
            (EmptyReason.NotEmpty, { Type: FieldType.Decimal } cell) => cell.Number,
            _ => null,
        };

    private static string? SharedAsset(RowContext left, RowContext right) =>
        (left.Display("AssetClass"), right.Display("AssetClass")) switch
        {
            (("Bond" or "Equity" or "Forward" or "Swap" or "Corporate") and var asset, var other) when string.Equals(asset, other, StringComparison.Ordinal) => asset,
            _ => null,
        };

    private static int? FeeSign(RowContext left, RowContext right, bool feesMatch) =>
        (left.Display("Side"), right.Display("Side")) switch
        {
            ({ } leftSide, { } rightSide) when string.Equals(leftSide, rightSide, StringComparison.Ordinal) => leftSide is "SELL" or "REC_FIXED" or "REC" ? -1 : 1,
            (null, null) when feesMatch && left.EmptyReasonOf("Side") is EmptyReason.BlankInSource && right.EmptyReasonOf("Side") is EmptyReason.BlankInSource => 1,
            _ => null,
        };

    private static decimal? Principal(decimal quantity, decimal price, string asset, MidpointMode midpoint) =>
        CheckedDecimal.Multiply(quantity, price) switch
        {
            { } raw => Rounding.Round(asset is "Bond" ? raw / 100m : raw, 2, midpoint),
            null => null,
        };
}
