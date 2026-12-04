using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

public sealed record RouteDeclaration(string Rule, string? Field, string? EqualsValue)
{
    /// <summary>Format version 2 only: the value of <see cref="EqualsValue"/> when the profile wrote it as a JSON number, so that 100 and 100.00 are one operand. Null when it is text, and always null in any other format version.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? EqualsNumber { get; init; }
}
