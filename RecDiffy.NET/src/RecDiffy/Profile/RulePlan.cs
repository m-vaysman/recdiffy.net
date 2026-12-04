using System.Text.Json.Serialization;
using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>One rule of a side, as compiled.</summary>
/// <param name="RuleId">The rule's id, such as <c>decimal.parse</c>.</param>
/// <param name="Phase">The phase the rule belongs to.</param>
/// <param name="Condition">The rule's <c>when</c>, or null when it runs on every row. In format version 1 the condition's field is read from a declared field that an earlier rule wrote, and otherwise from the source column of that name. In format version 2 it is read from the one column or field that <c>ConditionRead</c> names, and from nothing else.</param>
/// <param name="Writes">The declared fields the rule writes, as the rule declares them.</param>
/// <param name="ReadsFields">The declared fields the rule reads, as the rule declares them.</param>
/// <param name="ReadsColumns">The source columns the rule reads. In format version 1: the column named by its <c>from</c>, and the other columns the engine knows that rule id reads. In format version 2: the reads of <c>Reads</c> whose source is a column, and the condition's subject when that is a column, so a name that is only a declared field is never listed here. Unknown for a rule that is not one the engine ships, because the engine cannot know which columns such a rule reads.</param>
/// <param name="Call">The rule's parameters as the profile wrote them, such as the formats of a date.</param>
public sealed record RulePlan(
    string RuleId,
    RulePhase Phase,
    WhenClause? Condition,
    IReadOnlyList<string> Writes,
    IReadOnlyList<string> ReadsFields,
    KnownNames ReadsColumns,
    RuleCall Call)
{
    /// <summary>Format version 2: what the rule's <c>when</c> reads, decided at compile. Null when the rule has no condition, and in format version 1.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReadPlan? ConditionRead { get; init; }

    /// <summary>Format version 2: every source column and every field the rule reads, decided at compile, in the order the rule states them. Null in format version 1, and for a rule that states nothing about what it reads.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<RuleReadPlan>? Reads { get; init; }

    /// <summary>Format version 2: the type of value the rule writes, as the rule states it. Null when the rule writes nothing or states nothing, and in format version 1.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FieldType? WritesType { get; init; }

    /// <summary>Format version 2: where the number the rule writes comes from. Null when the rule writes no number, and in format version 1.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NumberOrigin? WritesNumber { get; init; }
}
