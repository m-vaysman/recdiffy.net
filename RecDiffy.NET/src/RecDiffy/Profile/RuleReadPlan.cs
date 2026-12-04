using System.Text.Json.Serialization;
using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>One read of a rule.</summary>
/// <param name="Argument">The argument of the rule call that names the read, such as <c>from</c>. Null for a field the rule reads whatever its arguments say.</param>
/// <param name="Read">What is read.</param>
public sealed record RuleReadPlan(string? Argument, ReadPlan Read);
