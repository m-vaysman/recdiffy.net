namespace RecDiffy;

public enum Side
{
    Left,
    Right,
}

public enum FieldType
{
    Decimal,
    Date,
    Symbol,
    Identifier,
    Text,
}

public enum FieldRole
{
    Key,
    Economic,
    Identity,
    Lifecycle,
    Package,
    Text,
}

public enum MidpointMode
{
    ToEven,
    AwayFromZero,
}

public enum DiagnosticSeverity
{
    Warning,
    Invalid,
    Fatal,
}

public readonly record struct FieldId(string Name)
{
    public override string ToString() => Name;
}

public readonly record struct SourceRef(string Source, string RowKey, int Ordinal);

// Why a cell holds no value. NotEmpty is also what a null written without a reason carries until RowContext.Write classifies it.
public enum EmptyReason : byte
{
    NotEmpty = 0,
    BlankInSource,
    NeverWritten,
    ErasedByRule,
    Unreadable,
    MembersDisagree,
    IncompleteSum,
    Overflow,
    ColumnAbsent,
    /// <summary>Profile format version 2: a rule's <c>when</c> condition was unknown for the row, because its subject is blank or unknown, so the rule did not run and the field it writes is unknown.</summary>
    ConditionUnknown,
}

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

public sealed record Diagnostic(string Code, DiagnosticSeverity Severity, string RuleId, string? Field, string? RawText);

public sealed record TraceStep(string RuleId, string Field, string? Raw, string? Canonical);

public sealed record ProfileError(string Code, string Message);

public enum SuppressionReason
{
    Superseded,
    CancelEvent,
    FullyCancelled,
}

public sealed class ProfileCompileException(IReadOnlyList<ProfileError> errors) : Exception(Format(errors))
{
    public IReadOnlyList<ProfileError> Errors { get; } = errors;

    private static string Format(IReadOnlyList<ProfileError> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return string.Join("; ", errors.Select(error => $"{error.Code}: {error.Message}"));
    }
}
