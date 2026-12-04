namespace RecDiffy;

public readonly record struct CanonicalCell(FieldType Type, bool IsNull, decimal Number, DateOnly Date, int Interned, string? Text)
{
    public EmptyReason Reason { get; init; }

    // Interned 0 is also the first pooled id. Callers must read IsNull before Interned.
    public static CanonicalCell Null(FieldType type) => new(type, true, 0m, default, 0, null);

    public static CanonicalCell Null(FieldType type, EmptyReason reason) => new(type, true, 0m, default, 0, null) { Reason = reason };

    // Two empty cells are equal whatever emptied them: the reason is not part of equality.
    public bool Equals(CanonicalCell other) =>
        Type == other.Type && IsNull == other.IsNull && Number == other.Number && Date == other.Date && Interned == other.Interned && string.Equals(Text, other.Text, StringComparison.Ordinal);

    public override int GetHashCode() => HashCode.Combine(Type, IsNull, Number, Date, Interned, Text);

    public static CanonicalCell FromDecimal(decimal value) => new(FieldType.Decimal, false, value, default, 0, null);

    public static CanonicalCell FromDate(DateOnly value) => new(FieldType.Date, false, 0m, value, 0, null);

    public static CanonicalCell FromInterned(FieldType type, int id) => new(type, false, 0m, default, id, null);

    // An empty string is stored as null. A blank cell and a missing cell read the same.
    public static CanonicalCell FromText(string? text) =>
        string.IsNullOrEmpty(text) ? Null(FieldType.Text) : new(FieldType.Text, false, 0m, default, 0, text);
}
