using System.Collections.Immutable;

namespace RecDiffy;

internal abstract record Column(string Name, FieldType Type)
{
    public static Column From(FieldDeclaration field, IReadOnlyList<IReadOnlyDictionary<string, CanonicalCell>> rows) =>
        field.Type switch
        {
            FieldType.Decimal => new DecimalColumn(field.Name, Values(rows, field.Name, cell => cell.Number), Nulls(rows, field.Name)),
            FieldType.Date => new DateColumn(field.Name, Values(rows, field.Name, cell => cell.Date), Nulls(rows, field.Name)),
            FieldType.Symbol or FieldType.Identifier => new IntColumn(field.Name, field.Type, Values(rows, field.Name, cell => cell.Interned), Nulls(rows, field.Name)),
            FieldType.Text => new TextColumn(field.Name, Values(rows, field.Name, cell => cell.Text), Nulls(rows, field.Name)),
            _ => throw new ArgumentOutOfRangeException(nameof(field), field.Type, "Unknown field type."),
        };

    // A missing or null cell stores default(T).
    // The null bitmap, not the value, records absence, so a real zero survives.
    private static ImmutableArray<T> Values<T>(IReadOnlyList<IReadOnlyDictionary<string, CanonicalCell>> rows, string name, Func<CanonicalCell, T> select) =>
        [.. rows.Select(row => row.TryGetValue(name, out var cell) && !cell.IsNull ? select(cell) : default)!];

    private static ImmutableArray<bool> Nulls(IReadOnlyList<IReadOnlyDictionary<string, CanonicalCell>> rows, string name) =>
        [.. rows.Select(row => !row.TryGetValue(name, out var cell) || cell.IsNull)];
}
