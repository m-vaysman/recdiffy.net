using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public readonly record struct CanonicalValue(FieldType Type, bool IsNull, decimal Number, DateOnly Date, int Interned, string? Text = null)
{
    /// <summary>Why the value is empty. <see cref="EmptyReason.NotEmpty"/> when it holds a value. It is not part of equality: two empty values are equal whatever emptied them.</summary>
    public EmptyReason Reason { get; init; }

    public bool Equals(CanonicalValue other) =>
        Type == other.Type && IsNull == other.IsNull && Number == other.Number && Date == other.Date && Interned == other.Interned && string.Equals(Text, other.Text, StringComparison.Ordinal);

    public override int GetHashCode() => HashCode.Combine(Type, IsNull, Number, Date, Interned, Text);
}
