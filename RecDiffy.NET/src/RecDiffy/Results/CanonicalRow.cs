using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public readonly struct CanonicalRow
{
    private readonly RowContext _row;

    internal CanonicalRow(RowContext row) => _row = row;

    public bool IsNull(string field) => _row.IsNull(field);

    // A null cell is reported as text. The field type is kept only when the cell has a value.
    public CanonicalValue this[string field] => _row.Values.TryGetValue(field, out var cell) && !cell.IsNull
        ? new CanonicalValue(cell.Type, false, cell.Number, cell.Date, cell.Interned, _row.Display(field))
        : new CanonicalValue(FieldType.Text, true, 0m, default, 0) { Reason = _row.EmptyReasonOf(field) };

    public string Text(string field) => _row.Display(field) ?? "";
}
