namespace RecDiffy;

// Format version 2 checks what the rules of a side write, from what each rule declares it reads and writes and from the
// conditions the profile gives it. The version 1 compiler checks a writer only against the writer just before it.
internal static class StrictWriters
{
    private const string FieldNotProduced = "FieldNotProduced";

    private const string WritesOwnInput = "WritesOwnInput";

    private const string AmbiguousWrite = "AmbiguousWrite";

    // One rule call that compiled, where it sits in the profile text, and its place in the order the side runs its rules.
    private sealed record Site(string Side, string Position, int Order, CompiledRule Compiled)
    {
        public IReadOnlyList<FieldId> Writes => Compiled.Rule.Writes;

        public bool WritesField(string field) => Writes.Any(write => write.Name == field);

        public bool Reads(string field) => Compiled.Rule.Reads.Any(read => read.Name == field);
    }

    public static IEnumerable<ProfileError> Errors(ProfileDocument document, RuleRegistry registry, IReadOnlyDictionary<string, SideCompilation> sides)
    {
        var sites = Sites(document, sides);
        return [.. Unfilled(document, sides), .. sites.SelectMany(site => OwnInput(site, registry)), .. Overlaps(sites)];
    }

    // The sites in the order each side runs them: identify, parse, derive, validate, each in profile order. A call the
    // compiler refused has no compiled rule, so it has no site.
    private static IReadOnlyList<Site> Sites(ProfileDocument document, IReadOnlyDictionary<string, SideCompilation> sides) =>
        [.. document.Normalization
            .OrderBy(side => side.Key, StringComparer.Ordinal)
            .Where(side => sides.ContainsKey(side.Key))
            .SelectMany(side => ProfileValidation.Phases(side.Value)
                .SelectMany(phase => phase.Calls.Select((call, index) => (Call: call, Position: $"normalization.{side.Key}.{phase.Phase}[{index.ToInvariant()}]")))
                .Select((entry, order) => (entry.Position, entry.Call, Order: order))
                .Select(entry => (entry.Position, entry.Order, Compiled: sides[side.Key].Rules.FirstOrDefault(rule => ReferenceEquals(rule.Call, entry.Call))))
                .Where(entry => entry.Compiled is not null)
                .Select(entry => new Site(side.Key, entry.Position, entry.Order, entry.Compiled!)))];

    // A field every path compares has to be written on each side. Version 1 checks this only for a field listed in diff.fields.
    private static IEnumerable<ProfileError> Unfilled(ProfileDocument document, IReadOnlyDictionary<string, SideCompilation> sides) =>
        document.Paths.SelectMany(path =>
        {
            var checkedElsewhere = (path.Diff?.Fields.Keys ?? []).Concat(path.Passes.SelectMany(pass => pass.Key.Concat(pass.Block).Concat(pass.Conserve))).ToHashSet(StringComparer.Ordinal);
            return document.Fields
                .Where(field => field.Role is FieldRole.Key or FieldRole.Economic && checkedElsewhere.Contains(field.Name) is false)
                .Where(field => sides.Values.Any(side => side.Written.Contains(field.Name) is false))
                .Select(field => new ProfileError(FieldNotProduced, $"Path '{path.Id}' compares '{field.Name}', which a side does not write."));
        });

    // A rule that says it does not rewrite its input, and still reads the field it writes, replaces what it read.
    private static IEnumerable<ProfileError> OwnInput(Site site, RuleRegistry registry) =>
        registry.TryGet(site.Compiled.Rule.RuleId, out var registration) && registration.Declaration is { RewritesInput: false }
            ? site.Writes
                .Where(write => site.Reads(write.Name))
                .Select(write => new ProfileError(
                    WritesOwnInput,
                    $"{site.Position}: {site.Compiled.Rule.RuleId} reads '{write.Name}' and writes it, and it does not rewrite its own input, so what it writes replaces what it read. Write the result to a different field."))
            : [];

    // Every pair of writers of one field on one side, not only a writer and the one before it. A later writer that reads the
    // field rewrites it and is exempt. Two conditions are exclusive only when they name the same field, give it different
    // values, and no rule between the two writers can change that field.
    private static IEnumerable<ProfileError> Overlaps(IReadOnlyList<Site> sites) =>
        sites.GroupBy(site => site.Side, StringComparer.Ordinal).SelectMany(side =>
        {
            var ordered = side.OrderBy(site => site.Order).ToArray();
            return ordered
                .SelectMany(site => site.Writes.Select(write => write.Name))
                .Distinct(StringComparer.Ordinal)
                .SelectMany(field =>
                {
                    var writers = ordered.Where(site => site.WritesField(field)).ToArray();
                    return writers
                        .SelectMany((later, index) => writers.Take(Math.Max(0, index - 1)).Select(earlier => (Earlier: earlier, Later: later)))
                        .Where(pair => pair.Later.Reads(field) is false && Exclusive(pair.Earlier, pair.Later, ordered) is false)
                        .Select(pair => new ProfileError(
                            AmbiguousWrite,
                            $"{side.Key} field '{field}' is written by '{pair.Earlier.Compiled.Rule.RuleId}' ({pair.Earlier.Position}) and '{pair.Later.Compiled.Rule.RuleId}' ({pair.Later.Position}), and nothing proves their conditions never both hold. Give them when clauses on one field that exclude each other."));
                });
        });

    private static bool Exclusive(Site earlier, Site later, IReadOnlyList<Site> ordered) =>
        WhenClause.MutuallyExclusive(earlier.Compiled.When, later.Compiled.When)
        && ordered.Any(site => site.Order >= earlier.Order && site.Order < later.Order && site.WritesField(earlier.Compiled.When!.Field)) is false;
}
