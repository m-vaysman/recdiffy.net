using System.Collections.Immutable;
using RecDiffy.Results;

namespace RecDiffy.RulePacks.Trading;

// Does the arithmetic of net cash close? The engine's gate has already asked whether the profile accepted every input, so this
// class reads no value from one side alone, treats no unknown as zero, and never prices an empty asset class. A blank the
// source states on both sides is zero on both. Anything else it cannot read leaves net cash unexplained.
internal sealed class AcceptedTermsNetCashAttribution : IAttribution
{
    private static readonly string[] NetCashRoots = ["Quantity", "Price", "Accrued", "Fees"];

    public string Name => "trading.netCash";

    public ImmutableArray<string> Roots { get; } = ["Quantity", "Price"];

    public AttributionStage Stage => AttributionStage.Finished;

    // The asset class must be the same on both sides and one the formula prices: Bond per 100, Equity, Forward, Swap or
    // Corporate per unit. Any other value, and an empty one, leaves net cash unexplained, as does a step past the decimal range.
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

    // A root that is not a step is not compared, and the gate has already seen that it does not differ. A root that did not
    // move contributes nothing. When no root has moved, the explained net is still a Break.
    public FieldOutcome Outcome(RootOutcomes roots) =>
        NetCashRoots.Select(field => roots.Moved(field) ? roots.Of(field) : FieldOutcome.Exact).ToArray() switch
        {
            var outcomes when outcomes.Contains(FieldOutcome.Break) => FieldOutcome.Break,
            var outcomes when outcomes.Contains(FieldOutcome.WithinTolerance) => FieldOutcome.WithinTolerance,
            _ => FieldOutcome.Break,
        };

    // The moved roots in the fixed root order, so the field declaration order cannot reorder AttributedTo (#218).
    public ImmutableArray<string> AttributedTo(RootOutcomes roots) => [.. NetCashRoots.Where(roots.Moved)];

    // The two sides of a term: each a value, or a blank the source states, which adds nothing. A side that is unknown is no term.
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

    // SELL, REC_FIXED and REC make the fee negative. A side the sources state blank on both rows has no sign to give, which only
    // matters when the fees differ.
    private static int? FeeSign(RowContext left, RowContext right, bool feesMatch) =>
        (left.Display("Side"), right.Display("Side")) switch
        {
            ({ } leftSide, { } rightSide) when string.Equals(leftSide, rightSide, StringComparison.Ordinal) => leftSide is "SELL" or "REC_FIXED" or "REC" ? -1 : 1,
            (null, null) when feesMatch && left.EmptyReasonOf("Side") is EmptyReason.BlankInSource && right.EmptyReasonOf("Side") is EmptyReason.BlankInSource => 1,
            _ => null,
        };

    // Bonds divide quantity times price by 100. A product past the decimal range is null.
    private static decimal? Principal(decimal quantity, decimal price, string asset, MidpointMode midpoint) =>
        CheckedDecimal.Multiply(quantity, price) switch
        {
            { } raw => Rounding.Round(asset is "Bond" ? raw / 100m : raw, 2, midpoint),
            null => null,
        };
}
