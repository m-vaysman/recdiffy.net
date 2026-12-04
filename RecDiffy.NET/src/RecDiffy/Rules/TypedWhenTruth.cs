namespace RecDiffy.Rules;

// Profile format version 2: a condition is true, false or unknown, read from what it names and the type of the operand the
// profile wrote. A field is read as its typed value, so 100 is 100.00, and a field that holds nothing is unknown: no column
// of the same name stands in for it. A source column is read as trimmed text. No display text and no raw cell stands in for
// a field. The shape of the answer is that of WhenTruth.
internal static class TypedWhenTruth
{
    public static Truth Of(TypedWhen? when, RowContext row) => when switch
    {
        null or { Operator: WhenOperator.None } => Truth.Yes,
        { Source: ReadSource.Field } => OfField(when, row),
        _ => OfColumn(when, row),
    };

    // An exemption needs established grounds, so the field applies when the condition holds on either side, does not when it
    // fails on both, and is not known otherwise.
    public static Truth Applies(TypedWhen? when, RowContext left, RowContext right) =>
        (Of(when, left), Of(when, right)) switch
        {
            (Truth.Yes, _) or (_, Truth.Yes) => Truth.Yes,
            (Truth.No, Truth.No) => Truth.No,
            _ => Truth.Unknown,
        };

    // A permission needs established grounds on both sides: one side failing the condition refuses it, and one side not
    // known leaves it not granted.
    public static Truth Grants(TypedWhen? when, RowContext left, RowContext right) =>
        (Of(when, left), Of(when, right)) switch
        {
            (Truth.No, _) or (_, Truth.No) => Truth.No,
            (Truth.Yes, Truth.Yes) => Truth.Yes,
            _ => Truth.Unknown,
        };

    // A route takes a row whose field holds the operand. A route that names the empty text takes a blank the source states, and
    // a field that holds nothing for any other reason is on no route.
    public static bool Routes(TypedWhen route, RowContext row) =>
        row.Values.TryGetValue(route.Field, out var cell) && cell.IsNull is false
            ? Holds(route, cell, row)
            : route.NamesEmpty && row.EmptyReasonOf(route.Field) is EmptyReason.BlankInSource;

    private static Truth OfField(TypedWhen when, RowContext row)
    {
        if (row.Values.TryGetValue(when.Field, out var cell) && cell.IsNull is false)
            return Known(Holds(when, cell, row));
        return row.EmptyReasonOf(when.Field) is EmptyReason.BlankInSource && when.NamesBlank
            ? Known(HoldsOnBlank(when))
            : Truth.Unknown;
    }

    // A column that is there and blank is a blank the source states. A column that is not there is not a blank.
    private static Truth OfColumn(TypedWhen when, RowContext row)
    {
        var present = row.Raw.TryGetValue(when.Field, out var raw);
        var text = present ? InvariantText.Of(raw)?.Trim() : null;
        if (string.IsNullOrWhiteSpace(text) is false)
            return Known(HoldsText(when, text!));
        return present && when.NamesBlank ? Known(HoldsOnBlank(when)) : Truth.Unknown;
    }

    private static Truth Known(bool holds) => holds ? Truth.Yes : Truth.No;

    private static bool Holds(TypedWhen when, CanonicalCell cell, RowContext row)
    {
        var found = false;
        for (var index = 0; index < when.Operands.Length && found is false; index++)
            found = Same(cell, when.Operands[index], row);
        return when.Operator is WhenOperator.IsNot ? found is false : found;
    }

    private static bool HoldsText(TypedWhen when, string text)
    {
        var found = false;
        for (var index = 0; index < when.Operands.Length && found is false; index++)
            found = when.Operands[index] is { Number: null } operand && string.Equals(operand.Text, text, StringComparison.Ordinal);
        return when.Operator is WhenOperator.IsNot ? found is false : found;
    }

    private static bool HoldsOnBlank(TypedWhen when) => HoldsText(when, "");

    // A number is the same as a decimal cell of that value, a date as a date cell of that day, and text as the text of a
    // Symbol, Identifier or Text cell, exactly. A cell of any other kind than the operand's is not the same.
    private static bool Same(CanonicalCell cell, TypedOperand operand, RowContext row) => cell.Type switch
    {
        FieldType.Decimal => operand.Number is { } number && cell.Number == number,
        FieldType.Date => operand.Date is { } date && cell.Date == date,
        FieldType.Symbol => operand.Number is null && string.Equals(row.Pool.Symbol(cell.Interned), operand.Text, StringComparison.Ordinal),
        FieldType.Identifier => operand.Number is null && string.Equals(row.Pool.Identifier(cell.Interned).Value, operand.Text, StringComparison.Ordinal),
        FieldType.Text => operand.Number is null && string.Equals(cell.Text, operand.Text, StringComparison.Ordinal),
        _ => false,
    };
}
