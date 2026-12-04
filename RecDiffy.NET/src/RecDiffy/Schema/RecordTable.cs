using System.Collections.Immutable;

namespace RecDiffy;

internal sealed record RecordTable(IReadOnlyDictionary<string, Column> Columns, int Count)
{
    public static RecordTable FromRows(IReadOnlyList<FieldDeclaration> fields, IReadOnlyList<IReadOnlyDictionary<string, CanonicalCell>> rows) =>
        new(
            fields.ToImmutableDictionary(field => field.Name, field => Column.From(field, rows), StringComparer.Ordinal),
            rows.Count);

    // An unhandled column type reads as null, which hides every value of a new column type that misses this arm.
    public bool IsNull(int row, string field) => Columns[field] switch
    {
        DecimalColumn column => column.Nulls[row],
        DateColumn column => column.Nulls[row],
        IntColumn column => column.Nulls[row],
        TextColumn column => column.Nulls[row],
        _ => true,
    };

    public decimal Decimal(int row, string field) => Columns[field] switch
    {
        DecimalColumn column => column.Values[row],
        var other => throw new ArgumentException($"'{other.Name}' is {other.Type}, not a decimal column.", nameof(field)),
    };

    public ReadOnlySpan<decimal> DecimalColumn(string field) => Columns[field] switch
    {
        DecimalColumn column => column.Values.AsSpan(),
        var other => throw new ArgumentException($"'{other.Name}' is {other.Type}, not a decimal column.", nameof(field)),
    };
}
