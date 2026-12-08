using RecDiffy.Infrastructure.Helpers;
using System.Collections.Immutable;
using System.Text.Json.Serialization;


namespace RecDiffy;

public sealed record RuleCall(
    string Rule,
    WhenClause? When,
    IReadOnlyDictionary<string, string> Strings,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Lists,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Maps)
{
    public string Rule { get; } = Rule.IsBlank() ? throw new ArgumentNullException(nameof(Rule)) : Rule;

}
