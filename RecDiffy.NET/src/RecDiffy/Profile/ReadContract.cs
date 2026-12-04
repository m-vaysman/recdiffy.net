using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

// The read contract of a format version 2 profile: what every condition, every rule argument and every attribution names,
// decided once at compile. A name stands for one source column or one declared field, never for one and then the other.
// Nothing at run time resolves a name again: it reads what is recorded here.

// One read as the compiler decided it. Field is the declaration of the field read. It is null for a source column, and for
// a field name that the profile does not declare, which only an attribution input can be.
internal sealed record ResolvedRead(ReadSource Source, string Name, FieldDeclaration? Field)
{
    public ReadPlan Plan => new(Name, Source, Field?.Type, Field is { Type: FieldType.Decimal, Scale: var scale } ? scale : null);
}

// One read of a rule. Argument is the argument of the call that names it, or null for a field the rule reads whatever its
// arguments say. WrittenEarlier is true for a field that an earlier rule of the same side writes, and false for a column.
internal sealed record RuleRead(string? Argument, ResolvedRead Read, bool WrittenEarlier);

// What one compiled rule reads and writes. Reads is null for a rule that declares nothing about what it reads.
internal sealed record RuleReads(RuleRead? Condition, ImmutableArray<RuleRead>? Reads, FieldType? WritesType, NumberOrigin? WritesNumber);

internal sealed record AttributionRead(AttributionInputRole Role, ResolvedRead Read);

// What the comparison of one field reads beside the field itself. A condition is held against the left row and the right row,
// so a column it names is listed on both sides. Inputs is null when the field has no attribution or the attribution declares nothing.
internal sealed record ComparedReads(ResolvedRead? ApplicableWhen, ResolvedRead? ToleranceWhen, ImmutableArray<AttributionRead>? Inputs);

// Compared is keyed by the name of the field, for each field the path's diff declares.
internal sealed record PathReads(ResolvedRead? Route, ImmutableDictionary<string, ComparedReads> Compared);

// Left and Right are in the order of CompiledProfile.LeftRules and RightRules, one entry for each rule. Paths is in the order
// of the document's paths.
internal sealed record ReadContract(ImmutableArray<RuleReads> Left, ImmutableArray<RuleReads> Right, ImmutableArray<PathReads> Paths)
{
    public ImmutableArray<RuleReads> For(Side side) => side is Side.Left ? Left : Right;
}

internal sealed record ReadResolution(ReadContract? Contract, ImmutableArray<ProfileError> Errors)
{
    public static ReadResolution None { get; } = new(null, []);
}

internal static class ReadResolver
{
    private const string UnknownColumn = "UnknownColumn";

    private const string UnknownField = "UnknownField";

    private const string FieldReadBeforeWrite = "FieldReadBeforeWrite";

    // One side of the profile: its name, the declared fields, and the source columns it lists.
    private sealed record Scope(string Side, FieldSchema Schema, IReadOnlySet<string> Listed);

    // A name one argument of one rule call gives. Given is false when the call leaves the argument out and the rule reads its default.
    private sealed record Named(SourceArgument Source, string Name, bool Given);

    private sealed record Walk(ImmutableHashSet<string> Written, ImmutableArray<RuleReads> Rules, ImmutableArray<ProfileError> Errors)
    {
        public static Walk Start { get; } = new(ImmutableHashSet.Create<string>(StringComparer.Ordinal), [], []);
    }

    // A condition names the declared field when there is one, and otherwise the listed column.
    public static ResolvedRead? Subject(string name, FieldSchema schema, IReadOnlySet<string> listed)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(listed);
        return Field(name, schema) ?? Column(name, listed);
    }

    // A rule argument names what its rule declares: a column, a field, or the column when the side lists one and otherwise the field.
    public static ResolvedRead? Argument(ReadTarget target, string name, FieldSchema schema, IReadOnlySet<string> listed)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(listed);
        return target switch
        {
            ReadTarget.Column => Column(name, listed),
            ReadTarget.Field => Field(name, schema),
            _ => Column(name, listed) ?? Field(name, schema),
        };
    }

    public static IReadOnlySet<string>? Listed(ProfileDocument document, string side)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.SourceColumns.TryGetValue(side, out var columns) ? columns.ToImmutableHashSet(StringComparer.Ordinal) : null;
    }

    // A side that lists no columns is refused elsewhere (MissingColumns), and nothing can be resolved against it.
    public static ReadResolution Resolve(ProfileDocument document, RuleRegistry registry, IReadOnlyDictionary<string, SideCompilation> sides)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(sides);
        if (Listed(document, "left") is not { } leftColumns || Listed(document, "right") is not { } rightColumns)
            return ReadResolution.None;

        var schema = new FieldSchema(document.Fields);
        var left = SideReads(document, registry, sides, new Scope("left", schema, leftColumns));
        var right = SideReads(document, registry, sides, new Scope("right", schema, rightColumns));
        var both = leftColumns.Intersect(rightColumns, StringComparer.Ordinal).ToImmutableHashSet(StringComparer.Ordinal);
        ImmutableArray<PathReads> paths = [.. document.Paths.Select(path => PathOf(path, schema, both, registry.Attributions))];
        return new ReadResolution(new ReadContract(left.Rules, right.Rules, paths), [.. left.Errors, .. right.Errors]);
    }

    // The rules in the order the side runs them, each resolved against what the rules before it write.
    private static Walk SideReads(ProfileDocument document, RuleRegistry registry, IReadOnlyDictionary<string, SideCompilation> sides, Scope scope)
    {
        var positions = document.Normalization.TryGetValue(scope.Side, out var normalization)
            ? ProfileValidation.Phases(normalization)
                .SelectMany(phase => phase.Calls.Select((call, index) => (Call: call, Position: $"normalization.{scope.Side}.{phase.Phase}[{index.ToInvariant()}]")))
                .ToArray()
            : [];
        var rules = sides.TryGetValue(scope.Side, out var side) ? side.Rules : [];
        return rules.Aggregate(Walk.Start, (walk, compiled) =>
        {
            var position = positions.FirstOrDefault(entry => ReferenceEquals(entry.Call, compiled.Call)).Position ?? $"normalization.{scope.Side}";
            var declaration = registry.TryGet(compiled.Rule.RuleId, out var registration) ? registration.Declaration : null;
            var (reads, errors) = RuleOf(compiled, declaration, position, scope, walk.Written);
            return new Walk(walk.Written.Union(compiled.Rule.Writes.Select(write => write.Name)), walk.Rules.Add(reads), walk.Errors.AddRange(errors));
        });
    }

    private static (RuleReads Reads, IReadOnlyList<ProfileError> Errors) RuleOf(CompiledRule compiled, RuleDeclaration? declaration, string position, Scope scope, IReadOnlySet<string> written)
    {
        var condition = compiled.When is { } when && Subject(when.Field, scope.Schema, scope.Listed) is { } subject
            ? Read(null, subject, written)
            : null;
        if (declaration is null || compiled.Call is not { } call)
            return (new RuleReads(condition, null, null, null), []);

        var rule = compiled.Rule;
        var named = declaration.Sources.SelectMany(source => Names(source, call)).ToArray();
        var resolved = named.Select(name => (Name: name, Read: Argument(name.Source.Target, name.Name, scope.Schema, scope.Listed))).ToArray();
        RuleRead[] arguments = [.. resolved.Where(entry => entry.Read is not null).Select(entry => Read(entry.Name.Source.Name, entry.Read!, written))];
        var target = call.Strings.GetValueOrDefault("to");
        var always = rule.Reads
            .Select(field => field.Name)
            .Where(name => arguments.Any(argument => argument.Read is { Source: ReadSource.Field } && argument.Read.Name == name) is false)
            .Select(name => Read(name == target ? "to" : null, Field(name, scope.Schema) ?? new ResolvedRead(ReadSource.Field, name, null), written));
        ProfileError[] errors = [.. resolved.Select(entry => Refusal(compiled, entry.Name, entry.Read, position, scope, written)).OfType<ProfileError>()];
        return (new RuleReads(condition, [.. arguments, .. always], WritesType(declaration, rule, scope.Schema), declaration.Number), errors);
    }

    private static RuleRead Read(string? argument, ResolvedRead read, IReadOnlySet<string> written) =>
        new(argument, read, read.Source is ReadSource.Field && written.Contains(read.Name));

    // The names one argument gives: its text, each item of its list, or the rule's default when the call leaves it out.
    private static IEnumerable<Named> Names(SourceArgument source, RuleCall call) =>
        source switch
        {
            { OnlyWith: { } needed } when (call.Strings.ContainsKey(needed) || call.Lists.ContainsKey(needed)) is false => [],
            _ when call.Strings.TryGetValue(source.Name, out var text) => [new Named(source, text, true)],
            _ when call.Lists.TryGetValue(source.Name, out var items) => items.Select(item => new Named(source, item, true)),
            { Default: { } fallback } => [new Named(source, fallback, false)],
            _ => [],
        };

    // A refusal the checks before this one do not already give. SourceColumnCheck refuses a column argument it knows whose
    // name is neither declared nor listed, and the compiler refuses a field in the rule's own Reads that is undeclared or unwritten.
    private static ProfileError? Refusal(CompiledRule compiled, Named name, ResolvedRead? read, string position, Scope scope, IReadOnlySet<string> written)
    {
        var rule = compiled.Rule;
        var where = $"{position}.{name.Source.Name}";
        var ownRead = rule.Reads.Any(field => field.Name == name.Name);
        var declared = scope.Schema.TryGet(name.Name, out _);
        var knownColumn = name.Given && compiled.Call is { } call && SourceColumnCheck.ColumnReferences(call).Any(reference => reference.Parameter == name.Source.Name);
        return (read, name.Source.Target) switch
        {
            (null, ReadTarget.Field) when ownRead is false =>
                new ProfileError(UnknownField, $"{where}: {rule.RuleId} reads the field '{name.Name}', which is not a declared field."),
            (null, ReadTarget.Column) when declared =>
                new ProfileError(UnknownColumn, $"{where}: {rule.RuleId} reads '{name.Name}' from the source, and sources.{scope.Side}.columns does not list a column of that name. The declared field '{name.Name}' is not what this rule reads. List the column the {scope.Side} file has."),
            (null, ReadTarget.Column or ReadTarget.ColumnElseField) when knownColumn is false =>
                new ProfileError(UnknownColumn, $"{where} names '{name.Name}' on the {scope.Side} side, which is neither a declared field nor a column listed in sources.{scope.Side}.columns."),
            ({ Source: ReadSource.Field }, _) when written.Contains(name.Name) is false && ownRead is false =>
                new ProfileError(FieldReadBeforeWrite, $"{where}: {rule.RuleId} reads '{name.Name}', which sources.{scope.Side}.columns does not list, so it names the declared field, and no earlier rule on the {scope.Side} side writes that field."),
            _ => null,
        };
    }

    // The one type a rule declares, or, for a rule that declares several, the type of the field it writes.
    private static FieldType? WritesType(RuleDeclaration declaration, INormalizationRule rule, FieldSchema schema) =>
        declaration.Writes switch
        {
            [] => null,
            [var only] => only,
            var several => rule.Writes is [var written] && schema.TryGet(written.Name, out var field) && several.Contains(field.Type) ? field.Type : null,
        };

    private static PathReads PathOf(PathDeclaration path, FieldSchema schema, IReadOnlySet<string> both, AttributionRegistry attributions) =>
        new(
            path.Route is { Rule: "route.byField", Field: { } routed } ? Subject(routed, schema, both) : null,
            (path.Diff?.Fields ?? ImmutableDictionary<string, FieldDiffDeclaration>.Empty)
                .ToImmutableDictionary(pair => pair.Key, pair => ComparedOf(pair.Value, schema, both, attributions), StringComparer.Ordinal));

    private static ComparedReads ComparedOf(FieldDiffDeclaration diff, FieldSchema schema, IReadOnlySet<string> both, AttributionRegistry attributions) =>
        new(
            diff.ApplicableWhen is { } applicable ? Subject(applicable.Field, schema, both) : null,
            diff.Tolerance.When is { } when ? Subject(when.Field, schema, both) : null,
            attributions.InputsOf(diff.Attributed ?? diff.Tolerance.Attributed) is { } inputs
                ? [.. inputs.Inputs.Select(input => new AttributionRead(input.Role, Field(input.Field, schema) ?? new ResolvedRead(ReadSource.Field, input.Field, null)))]
                : null);

    private static ResolvedRead? Column(string name, IReadOnlySet<string> listed) =>
        listed.Contains(name) ? new ResolvedRead(ReadSource.Column, name, null) : null;

    private static ResolvedRead? Field(string name, FieldSchema schema) =>
        schema.TryGet(name, out var field) ? new ResolvedRead(ReadSource.Field, name, field) : null;
}
