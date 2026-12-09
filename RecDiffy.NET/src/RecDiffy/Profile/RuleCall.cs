using RecDiffy.Infrastructure.Helpers;
using System.Collections.Immutable;
using System.Text.Json.Serialization;


namespace RecDiffy;

/*
 Represents a call to a rule with its associated conditions and arguments.
 added immutability guarantees for the dictionaries and lists. 
*/
public sealed record RuleCall(
    string Rule,
    WhenClause? When,
    IReadOnlyDictionary<string, string> Strings,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Lists,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Maps)
{
    public string Rule { get; } = Rule.IsBlank() ? throw new ArgumentNullException(nameof(Rule)) : Rule;

    public IReadOnlyDictionary<string, string> Strings { get; } =
        (Strings ?? throw new ArgumentNullException(nameof(Strings)))
            .ToImmutableDictionary(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, IReadOnlyList<string>> Lists { get; } =
        (Lists ?? throw new ArgumentNullException(nameof(Lists)))
            .ToImmutableDictionary(
                pair => pair.Key,
                pair => (IReadOnlyList<string>)(pair.Value ?? throw new ArgumentException("List values cannot be null.", nameof(Lists))).ToImmutableArray(),
                StringComparer.Ordinal);

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Maps { get; } =
        (Maps ?? throw new ArgumentNullException(nameof(Maps)))
            .ToImmutableDictionary(
                pair => pair.Key,
                pair => (IReadOnlyDictionary<string, string>)(pair.Value ?? throw new ArgumentException("Map values cannot be null.", nameof(Maps)))
                    .ToImmutableDictionary(StringComparer.Ordinal),
                StringComparer.Ordinal);
}
