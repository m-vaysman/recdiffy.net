using System.Text.Json.Serialization;
using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>A field a path compares. The engine compares every field whose role is Key or Economic.</summary>
/// <param name="Field">The declared field.</param>
/// <param name="Tolerance">The tolerance. A field the path does not declare is <c>Exact</c>.</param>
/// <param name="ApplicableWhen">The condition under which the field is compared, or null when it always is.</param>
/// <param name="Attribution">The name of the attribution that explains a difference, or null when there is none.</param>
public sealed record ComparedFieldPlan(FieldDeclaration Field, ToleranceDeclaration Tolerance, WhenClause? ApplicableWhen, string? Attribution)
{
    /// <summary>Format version 2: how the field's value is obtained when an entry combines rows, <c>sum</c> or <c>same</c>, or null when the profile declares nothing.</summary>
    public string? Combine { get; init; }

    /// <summary>Format version 2: what <see cref="ApplicableWhen"/> reads on the left row and on the right row, decided at compile. Null when there is no such condition, and in format version 1.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReadPlan? ApplicableWhenRead { get; init; }

    /// <summary>Format version 2: what the tolerance's <c>when</c> reads on the left row and on the right row, decided at compile. Null when there is no such condition, and in format version 1.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReadPlan? ToleranceWhenRead { get; init; }

    /// <summary>Format version 2: the fields the attribution states it reads, terms first. Null when the field has no attribution, when the attribution states nothing, and in format version 1.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AttributionInputPlan>? AttributionInputs { get; init; }
}
