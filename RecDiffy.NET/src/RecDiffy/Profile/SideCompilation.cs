using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record SideCompilation(ImmutableDictionary<string, WriteSite> WrittenSites, ImmutableList<ProfileError> Errors, ImmutableList<CompiledRule> Rules)
{
    public IReadOnlySet<string> Written => WrittenSites.Keys.ToHashSet(StringComparer.Ordinal);

    public static SideCompilation Empty { get; } = new(
        ImmutableDictionary.Create<string, WriteSite>(StringComparer.Ordinal),
        [],
        []);

    public SideCompilation Accept(string side, string phaseName, RulePhase phase, RuleCall call, FieldSchema schema, RuleSettings settings, RuleRegistry registry) =>
        registry.TryGet(call.Rule, out var registration) switch
        {
            false => Fail("UnknownRule", $"Rule '{call.Rule}' is not registered."),
            true when registration.Phase != phase => Fail("WrongPhase", $"Rule '{call.Rule}' is listed under {phaseName} but belongs to {registration.Phase}."),
            true when Missing(registration, call) is { } missing => Fail("MissingParameter", $"{side}.{call.Rule} is missing '{missing}'."),
            true when call.Strings.TryGetValue("to", out var target) && !schema.TryGet(target, out _) => Fail("UnknownField", $"{side}.{call.Rule} writes undeclared field '{target}'."),
            _ => Bind(side, call, registration, schema, settings),
        };

    // Checks that fail omit the call from the rule list and the write set. A later rule can still write that field.
    private SideCompilation Bind(string side, RuleCall call, NormalizationRegistration registration, FieldSchema schema, RuleSettings settings)
    {
        var rule = registration.CreateWithSettings(call, schema, settings);
        var readErrors = rule.Reads.Where(read => !WrittenSites.ContainsKey(read.Name) && !rule.Writes.Contains(read)).Select(read =>
            new ProfileError("FieldReadBeforeWrite", $"{side}.{call.Rule} reads '{read.Name}' before any rule writes it."));
        // Rewriting a field this rule also reads is allowed. Two writers that do not read the field conflict unless their when clauses exclude each other.
        var writeErrors = rule.Writes.Where(write =>
            WrittenSites.TryGetValue(write.Name, out var previous)
            && !rule.Reads.Any(read => read.Name == write.Name)
            && !WhenClause.MutuallyExclusive(previous.When, call.When)).Select(write =>
            new ProfileError("AmbiguousWrite", $"{side} field '{write.Name}' is written by '{WrittenSites[write.Name].Rule}' and '{call.Rule}'."));
        var unknown = ((FieldId[])[.. rule.Reads, .. rule.Writes]).Distinct().Where(field => schema.TryGet(field.Name, out _) is false).Select(field =>
            new ProfileError("UnknownField", $"{side}.{call.Rule} uses undeclared field '{field.Name}'."));
        ProfileError[] errors = [.. readErrors, .. writeErrors, .. unknown];
        var written = rule.Writes.Aggregate(WrittenSites, (sites, write) => sites.SetItem(write.Name, new WriteSite(call.Rule, call.When)));
        return errors.Length == 0
            ? this with { WrittenSites = written, Rules = Rules.Add(new CompiledRule(rule, call.When, call)) }
            : this with { Errors = Errors.AddRange(errors) };
    }

    private SideCompilation Fail(string code, string message) => this with { Errors = Errors.Add(new ProfileError(code, message)) };

    // The name fields is required as a list. Every other required name may sit in the string bag or the list bag.
    private static string? Missing(NormalizationRegistration registration, RuleCall call) =>
        registration.Required.FirstOrDefault(required => required switch
        {
            "fields" => !call.Lists.ContainsKey(required),
            _ => !call.Strings.ContainsKey(required) && !call.Lists.ContainsKey(required),
        });
}
