using RecDiffy.Results;
using static RecDiffy.Tests.Issue73FormatOneGrid;

namespace RecDiffy.Tests;

// Issue 73, decision D18: the rule that docs/RESULTS.md states for the format version 1 results that changed, as one predicate that
// reads the generated case alone: what the profile declares, which rules wrote what on each row, and the values of the rows. It does
// not call the engine's gate, and it knows nothing of the examples the document lists.
//
// A format version 1 net cash field that the release explained is a Break with no attribution when the explanation is unavailable and
// the field's own tolerance does not accept its measured difference, and is as the release gave it in every other case. "Does not accept"
// means the field would be a Break if it had no "attributed" beside it: no tolerance, or a tolerance whose own "when" does not hold on the
// entry, accepts nothing. The explanation is unavailable unless every input it reads is established and agrees:
//   - Each of Quantity, Price, Accrued and Fees holds, on each row, a number (a decimal that a rule wrote) or a blank the source states.
//     It holds neither if the profile declares it with a type other than Decimal and the row holds a value, if no rule wrote it on the row,
//     or if the rule that tried left it empty for any reason (a column the source lacks, a fee fees.inferFromNet could not infer).
//     A term the profile does not declare is read as a stated blank, which is established.
//   - A term the entry does not compare (exempt by applicableWhen, declared with a role other than Key or Economic, or not declared) has the same
//     amount on both rows.
//   - AssetClass is established on both rows, with the same text, and is one the formula prices: Bond, Equity, Forward, Swap or Corporate.
//   - Side is established on both rows with the same text, or is a blank the source states on both rows (or is not declared) and the
//     fee is the same on both rows, because no sign can be given to a fee that moved.
// "A row" is the row the entry compares, as the result reports it. For an entry of one row against one row it is that row. For an entry that
// combines several rows on a side it is the combined row: a field the members disagree on is not established, a sum with an empty member after
// a valued one is not established, and in format version 1 a sum whose first member is blank still reads as a blank the source states, as it
// always did. This predicate models one row against one row; Issue73FormatOneGroupTests pins the combined row with hand-made trades.
internal static class Issue73FormatOneRule
{
    private enum Held
    {
        Value,
        Blank,
        Unknown,
    }

    // What a row holds in an input: a number or a text, a blank the source states, or nothing established.
    private readonly record struct Reading(Held Held, decimal? Amount = null, string? Text = null);

    private static readonly Reading Blank = new(Held.Blank);

    private static readonly Reading Unknown = new(Held.Unknown);

    private static readonly string[] Priced = ["Bond", "Equity", "Forward", "Swap", "Corporate"];

    private static bool Established(Reading reading) =>
        reading.Held is Held.Blank || (reading.Held is Held.Value && reading.Amount is not null);

    private static decimal AmountOf(Reading reading) => reading.Amount ?? 0m;

    private static (decimal? Left, decimal? Right) RawOf(Case grid, string term) => term switch
    {
        "Quantity" => grid.Quantity,
        "Price" => grid.Price,
        "Accrued" => grid.Accrued,
        _ => grid.Fees,
    };

    // What the row holds in a term.
    private static Reading Term(Case grid, string term, bool left)
    {
        var role = RoleOf(grid.Shape, term);
        var gate = left ? grid.Gate.Left : grid.Gate.Right;
        var raw = left ? RawOf(grid, term).Left : RawOf(grid, term).Right;
        return role switch
        {
            Role.Undeclared => Blank,
            Role.Inferred => CannotInfer(grid, left) ? Unknown : new Reading(Held.Value, 0m),
            _ when TermWritten(role, gate) is false => Unknown,
            Role.Text => raw is null ? Blank : new Reading(Held.Value),
            _ => raw is { } amount ? new Reading(Held.Value, amount) : Blank,
        };
    }

    // What the row holds in the asset class (selector true) or the side.
    private static Reading Selected(Case grid, bool asset, bool left)
    {
        var selector = asset ? grid.Shape.Asset : grid.Shape.Side;
        var gate = left ? grid.Gate.Left : grid.Gate.Right;
        var text = asset ? (left ? grid.Asset.Left : grid.Asset.Right) : (left ? grid.Side.Left : grid.Side.Right);
        return selector switch
        {
            Selector.Undeclared => Blank,
            _ when SelectorWritten(selector, gate) is false => Unknown,
            _ => text.Length == 0 ? Blank : new Reading(Held.Value, Text: text),
        };
    }

    private static bool Compares(Role role) => role is not (Role.Exempt or Role.ExemptGated or Role.Identity or Role.Undeclared);

    // Whether the fee differs between the rows, as the net cash the rows state includes it.
    private static bool FeeMovesBetweenRows(Case grid) =>
        grid.Shape.Fees is Role.Inferred ? FeeMoves(grid) : AmountOf(Term(grid, "Fees", left: true)) != AmountOf(Term(grid, "Fees", left: false));

    // Why the explanation of net cash is unavailable in format version 1, from the case alone: one entry for each input that fails. Empty when it is available.
    public static string[] Reasons(Case grid)
    {
        var reasons = new List<string>();
        foreach (var term in new[] { "Quantity", "Price", "Accrued", "Fees" })
        {
            var (left, right) = (Term(grid, term, left: true), Term(grid, term, left: false));
            if (left.Held is Held.Unknown || right.Held is Held.Unknown)
                reasons.Add("a term no rule established on the row");
            else if (Established(left) is false || Established(right) is false)
                reasons.Add("a term that holds a value but is not a number");
            else if (Compares(RoleOf(grid.Shape, term)) is false && AmountOf(left) != AmountOf(right))
                reasons.Add("a term the entry does not compare differs");
        }

        var (assetLeft, assetRight) = (Selected(grid, asset: true, left: true), Selected(grid, asset: true, left: false));
        if (assetLeft.Held is Held.Unknown || assetRight.Held is Held.Unknown)
            reasons.Add("an asset class no rule established on the row");
        else if (assetLeft.Held != assetRight.Held || string.Equals(assetLeft.Text, assetRight.Text, StringComparison.Ordinal) is false)
            reasons.Add("an asset class that differs between the rows");
        else if (assetLeft.Held is Held.Blank || Priced.Contains(assetLeft.Text, StringComparer.Ordinal) is false)
            reasons.Add("an asset class that is blank on both rows or is not priced");
        var (sideLeft, sideRight) = (Selected(grid, asset: false, left: true), Selected(grid, asset: false, left: false));
        if (sideLeft.Held is Held.Unknown || sideRight.Held is Held.Unknown)
            reasons.Add("a side no rule established on the row");
        else if (sideLeft.Held != sideRight.Held || string.Equals(sideLeft.Text, sideRight.Text, StringComparison.Ordinal) is false)
            reasons.Add("a side that differs between the rows");
        else if (sideLeft.Held is Held.Blank && FeeMovesBetweenRows(grid))
            reasons.Add("a side that is blank on both rows and the fee moves");
        return [.. reasons];
    }

    public static bool Unavailable(Case grid) => Reasons(grid).Length > 0;

    // Every reason the rule can give, each of which the grid must reach.
    public static readonly string[] AllReasons =
    [
        "a term no rule established on the row",
        "a term that holds a value but is not a number",
        "a term the entry does not compare differs",
        "an asset class no rule established on the row",
        "an asset class that differs between the rows",
        "an asset class that is blank on both rows or is not priced",
        "a side no rule established on the row",
        "a side that differs between the rows",
        "a side that is blank on both rows and the fee moves",
    ];

    // Whether the field's own tolerance accepts a difference of this size on the entry: the tolerance written beside "attributed", and its own "when" holds on both
    // rows. With none, or when its "when" does not hold (ignoreCondition false), it accepts nothing. A bound is inclusive. The relative bound is a share of the larger of
    // the two amounts.
    public static bool Accepts(Case grid, decimal difference, bool ignoreCondition = false)
    {
        if (grid.Shape.Tolerance is not { } own || (own.Conditional && ignoreCondition is false && grid.Gate is not ("Y", "Y")))
            return false;
        var size = Math.Abs(difference);
        var (left, right) = Nets(grid);
        var scale = Math.Max(Math.Abs(left ?? 0m), Math.Abs(right ?? 0m));
        return (own.Absolute is { } absolute && size <= absolute) || (own.Relative is { } relative && scale != 0m && size <= relative * scale);
    }

    // Whether the net cash difference of the rows is a difference at all, and the field's own tolerance does not accept it: the field would be a Break if it had no "attributed".
    public static bool NotAcceptedByItsOwnTolerance(Case grid) =>
        NetDifference(grid) is var difference && difference != 0m && Accepts(grid, difference) is false;

    // The release explained net cash when it gave WithinTolerance to a difference that the tolerance of the field itself does not accept.
    public static bool ExplainedByTheRelease(Case grid, Seen net) =>
        net.Outcome is FieldOutcome.WithinTolerance && NotAcceptedByItsOwnTolerance(grid);

    public static bool IsBreakWithNoRoots(Seen net) => net.Outcome is FieldOutcome.Break && net.AttributedTo.Length == 0;
}
