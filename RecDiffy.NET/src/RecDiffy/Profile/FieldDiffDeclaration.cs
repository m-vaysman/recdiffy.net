using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

public sealed record FieldDiffDeclaration(ToleranceDeclaration Tolerance, string? Attributed, WhenClause? ApplicableWhen)
{
    /// <summary>Format version 2 only: how the field's value is obtained on an entry that combines several rows on a side, <c>sum</c> or <c>same</c>. Null when the profile declares nothing.</summary>
    public string? Combine { get; init; }
}
