namespace RecDiffy.Rules;

internal enum Truth
{
    No,
    Yes,
    Unknown,
}

// Profile format version 2: a condition is true, false or unknown. WhenMatcher.Holds stays two-valued, for version 1.
internal static class WhenTruth
{
    // A condition is unknown when its subject is empty, for any reason, and it never reads an empty subject as a value. The one
    // exception is a clause that itself names the empty text (equals "", notEquals "", or an in list holding ""): its author is
    // testing whether the subject is blank, and a blank the source states answers that.
    public static Truth Of(WhenClause? when, RowContext row) => when switch
    {
        null => Truth.Yes,
        { EqualsValue: null, NotEquals: null, In: null } => Truth.Yes,
        _ when Established(when, row) => WhenMatcher.Holds(when, row) ? Truth.Yes : Truth.No,
        _ => Truth.Unknown,
    };

    // An exemption needs established grounds, so the field applies when the condition holds on either side, does not when it
    // fails on both, and is not known otherwise.
    public static Truth Applies(WhenClause? when, RowContext left, RowContext right) =>
        (Of(when, left), Of(when, right)) switch
        {
            (Truth.Yes, _) or (_, Truth.Yes) => Truth.Yes,
            (Truth.No, Truth.No) => Truth.No,
            _ => Truth.Unknown,
        };

    // A permission needs established grounds on both sides: one side failing the condition refuses it, and one side not
    // known leaves it not granted.
    public static Truth Grants(WhenClause? when, RowContext left, RowContext right) =>
        (Of(when, left), Of(when, right)) switch
        {
            (Truth.No, _) or (_, Truth.No) => Truth.No,
            (Truth.Yes, Truth.Yes) => Truth.Yes,
            _ => Truth.Unknown,
        };

    private static bool Established(WhenClause when, RowContext row) =>
        string.IsNullOrWhiteSpace(WhenMatcher.Text(row, when.Field)) is false
        || (Reason(row, when.Field) is EmptyReason.BlankInSource && NamesBlank(when));

    // Why the subject holds no text. A canonical field keeps the reason its cell was emptied for. A raw column that is there and
    // blank is a blank source cell, and a column that is not there is not a blank.
    private static EmptyReason Reason(RowContext row, string field) =>
        row.Values.TryGetValue(field, out var cell)
            ? cell.IsNull ? row.EmptyReasonOf(field) : EmptyReason.BlankInSource
            : row.Raw.ContainsKey(field) ? EmptyReason.BlankInSource : EmptyReason.ColumnAbsent;

    private static bool NamesBlank(WhenClause when) => when switch
    {
        { EqualsValue: { } expected } => string.IsNullOrWhiteSpace(expected),
        { NotEquals: { } excluded } => string.IsNullOrWhiteSpace(excluded),
        { In: { } values } => values.Any(string.IsNullOrWhiteSpace),
        _ => false,
    };
}
