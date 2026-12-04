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

// What one compiled rule reads and writes. Reads is null for a rule that declares nothing about what it reads. Typed is the
// rule's condition as the run reads it, with its operands fixed: null when the rule has no condition.
internal sealed record RuleReads(RuleRead? Condition, ImmutableArray<RuleRead>? Reads, FieldType? WritesType, NumberOrigin? WritesNumber)
{
    public TypedWhen? Typed { get; init; }
}

internal sealed record AttributionRead(AttributionInputRole Role, ResolvedRead Read);

// What the comparison of one field reads beside the field itself. A condition is held against the left row and the right row,
// so a column it names is listed on both sides. Inputs is null when the field has no attribution or the attribution declares nothing.
internal sealed record ComparedReads(ResolvedRead? ApplicableWhen, ResolvedRead? ToleranceWhen, ImmutableArray<AttributionRead>? Inputs)
{
    public TypedWhen? ApplicableTyped { get; init; }

    public TypedWhen? ToleranceTyped { get; init; }
}

// Compared is keyed by the name of the field, for each field the path's diff declares.
internal sealed record PathReads(ResolvedRead? Route, ImmutableDictionary<string, ComparedReads> Compared)
{
    public TypedWhen? RouteTyped { get; init; }
}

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

    private const string TextArgumentOnTypedField = "TextArgumentOnTypedField";

    private const string AttributedOnNonDecimalField = "AttributedOnNonDecimalField";

    private const string AttributionTermNotDecimal = "AttributionTermNotDecimal";

    // One side of the profile: its name, the declared fields, and the source columns it lists.
    private sealed record Scope(string Side, FieldSchema Schema, IReadOnlySet<string> Listed);

    // A name one argument of one rule call gives. Given is false when the call leaves the argument out and the rule reads its default.
    private sealed record Named(SourceArgument Source, string Name, bool Given);

    private sealed record Walk(ImmutableHashSet<string> Written, ImmutableArray<RuleReads> Rules, ImmutableArray<ProfileError> Errors)
    {
        public static Walk Start { get; } = new(ImmutableHashSet.Create<string>(StringComparer.Ordinal), [], []);
    }

    public static ResolvedRead? Subject(string name, FieldSchema schema, IReadOnlySet<string> listed)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(listed);
        return Field(name, schema) ?? Column(name, listed);
    }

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
        var paths = document.Paths.Select((path, index) => PathOf(path, index, schema, both, registry.Attributions)).ToArray();
        return new ReadResolution(
            new ReadContract(left.Rules, right.Rules, [.. paths.Select(path => path.Reads)]),
            [.. left.Errors, .. right.Errors, .. paths.SelectMany(path => path.Errors)]);
    }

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
        var subject = compiled.When is { } when ? Subject(when.Field, scope.Schema, scope.Listed) : null;
        var condition = subject is not null ? Read(null, subject, written) : null;
        var typed = compiled.When is { } clause && subject is not null ? TypedWhen.Of(clause, subject) : null;
        ProfileError[] operandErrors = compiled.When is { } checkedClause && subject is not null ? [.. StrictOperands.Errors($"{position}.when", subject, checkedClause)] : [];
        if (declaration is null || compiled.Call is not { } call)
            return (new RuleReads(condition, null, null, null) { Typed = typed }, operandErrors);

        var rule = compiled.Rule;
        var named = declaration.Sources.SelectMany(source => Names(source, call)).ToArray();
        var resolved = named.Select(name => (Name: name, Read: Argument(name.Source.Target, name.Name, scope.Schema, scope.Listed))).ToArray();
        RuleRead[] arguments = [.. resolved.Where(entry => entry.Read is not null).Select(entry => Read(entry.Name.Source.Name, entry.Read!, written))];
        var target = call.Strings.GetValueOrDefault("to");
        var always = rule.Reads
            .Select(field => field.Name)
            .Where(name => arguments.Any(argument => argument.Read is { Source: ReadSource.Field } && argument.Read.Name == name) is false)
            .Select(name => Read(name == target ? "to" : null, Field(name, scope.Schema) ?? new ResolvedRead(ReadSource.Field, name, null), written));
        ProfileError[] errors = [.. operandErrors, .. resolved.Select(entry => Refusal(compiled, entry.Name, entry.Read, position, scope, written)).OfType<ProfileError>(), .. StrictWrittenTypes.Errors(position, rule, declaration, scope.Schema), .. FixedTextErrors(position, rule, declaration, scope.Schema)];
        return (new RuleReads(condition, [.. arguments, .. always], WritesType(declaration, rule, scope.Schema), declaration.Number) { Typed = typed }, errors);
    }

    private static RuleRead Read(string? argument, ResolvedRead read, IReadOnlySet<string> written) =>
        new(argument, read, read.Source is ReadSource.Field && written.Contains(read.Name));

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
            ({ Source: ReadSource.Field, Field: { Type: FieldType.Decimal or FieldType.Date } typed }, _) when name.Source.ReadAsText =>
                new ProfileError(TextArgumentOnTypedField, $"{where}: {rule.RuleId} reads '{name.Source.Name}' as text, and '{name.Name}' is a {typed.Type} field, whose text is its formatted value, so equal values can read as different text (a Decimal keeps its scale: 1 and 1.00 differ). Name the source column that holds the text, or a Text, Symbol or Identifier field."),
            _ => null,
        };
    }

    private static IEnumerable<ProfileError> FixedTextErrors(string position, INormalizationRule rule, RuleDeclaration declaration, FieldSchema schema) =>
        declaration.TextFields
            .Select(name => schema.TryGet(name, out var field) ? field : null)
            .OfType<FieldDeclaration>()
            .Where(field => field.Type is FieldType.Decimal or FieldType.Date)
            .Select(field => new ProfileError(
                TextArgumentOnTypedField,
                $"{position}: {rule.RuleId} reads the field '{field.Name}' as text, and '{field.Name}' is a {field.Type} field, whose text is its formatted value, so equal values can read as different text (a Decimal keeps its scale: 1 and 1.00 differ). Declare '{field.Name}' as a Text, Symbol or Identifier field."));

    private static FieldType? WritesType(RuleDeclaration declaration, INormalizationRule rule, FieldSchema schema) =>
        declaration.Writes switch
        {
            [] => null,
            [var only] => only,
            var several => rule.Writes is [var written] && schema.TryGet(written.Name, out var field) && several.Contains(field.Type) ? field.Type : null,
        };

    private static (PathReads Reads, IReadOnlyList<ProfileError> Errors) PathOf(PathDeclaration path, int index, FieldSchema schema, IReadOnlySet<string> both, AttributionRegistry attributions)
    {
        var where = $"paths[{index.ToInvariant()}]";
        var route = path.Route is { Rule: "route.byField", Field: { } routed } ? Field(routed, schema) : null;
        var compared = (path.Diff?.Fields ?? ImmutableDictionary<string, FieldDiffDeclaration>.Empty)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => (pair.Key, Result: ComparedOf(pair.Key, pair.Value, $"{where}.diff.fields.{pair.Key}", schema, both, attributions)))
            .ToArray();
        ProfileError[] errors = [.. route is null ? [] : StrictOperands.RouteErrors($"{where}.route", route, path.Route), .. compared.SelectMany(pair => pair.Result.Errors)];
        return (
            new PathReads(route, compared.ToImmutableDictionary(pair => pair.Key, pair => pair.Result.Reads, StringComparer.Ordinal))
            {
                RouteTyped = route is null ? null : TypedWhen.OfRoute(path.Route, route),
            },
            errors);
    }

    private static (ComparedReads Reads, IReadOnlyList<ProfileError> Errors) ComparedOf(string field, FieldDiffDeclaration diff, string where, FieldSchema schema, IReadOnlySet<string> both, AttributionRegistry attributions)
    {
        var attribution = diff.Attributed ?? diff.Tolerance.Attributed;
        var applicable = diff.ApplicableWhen is { } applicableWhen ? Subject(applicableWhen.Field, schema, both) : null;
        var tolerance = diff.Tolerance.When is { } toleranceWhen ? Subject(toleranceWhen.Field, schema, both) : null;
        ProfileError[] errors =
        [
            .. applicable is not null && diff.ApplicableWhen is { } applicableClause ? StrictOperands.Errors($"{where}.applicableWhen", applicable, applicableClause) : [],
            .. tolerance is not null && diff.Tolerance.When is { } toleranceClause ? StrictOperands.Errors($"{where}.tolerance.when", tolerance, toleranceClause) : [],
            .. attribution is { } named ? AttributionErrors(where, field, diff, named, attributions.InputsOf(named), schema) : [],
        ];
        return (
            new ComparedReads(
                applicable,
                tolerance,
                attributions.InputsOf(diff.Attributed ?? diff.Tolerance.Attributed) is { } inputs
                    ? [.. inputs.Inputs.Select(input => new AttributionRead(input.Role, Field(input.Field, schema) ?? new ResolvedRead(ReadSource.Field, input.Field, null)))]
                    : null)
            {
                ApplicableTyped = applicable is not null && diff.ApplicableWhen is { } clause ? TypedWhen.Of(clause, applicable) : null,
                ToleranceTyped = tolerance is not null && diff.Tolerance.When is { } toleranceCondition ? TypedWhen.Of(toleranceCondition, tolerance) : null,
            },
            errors);
    }

    private static IEnumerable<ProfileError> AttributionErrors(string where, string field, FieldDiffDeclaration diff, string attribution, AttributionInputs? inputs, FieldSchema schema)
    {
        var beside = diff.Attributed is not null && schema.TryGet(field, out var compared) && compared.Type is not FieldType.Decimal
            ? [new ProfileError(AttributedOnNonDecimalField, $"{where}: attribution '{attribution}' is named beside '{field}', which is a {compared.Type} field. An attribution explains a difference in a Decimal field, and a cell that holds anything else reads as 0, so it would accept any difference. Declare '{field}' as a Decimal field, or leave the attribution out.")]
            : Array.Empty<ProfileError>();
        var read = (inputs?.Inputs ?? [])
            .Select(input => (Input: input, Declared: schema.TryGet(input.Field, out var declared) ? declared : null))
            .Where(entry => entry.Declared is not null);
        var terms = read
            .Where(entry => entry.Input.Role is AttributionInputRole.Term && entry.Declared!.Type is not FieldType.Decimal)
            .Select(entry => new ProfileError(AttributionTermNotDecimal, $"{where}: attribution '{attribution}' adds up '{entry.Input.Field}', which is a {entry.Declared!.Type} field. A term of its arithmetic must be a Decimal field, because a cell that holds anything else reads as 0. Declare '{entry.Input.Field}' as a Decimal field."));
        var selectors = read
            .Where(entry => entry.Input.Role is AttributionInputRole.Selector && entry.Declared!.Type is FieldType.Decimal or FieldType.Date)
            .Select(entry => new ProfileError(TextArgumentOnTypedField, $"{where}: attribution '{attribution}' reads '{entry.Input.Field}' as text to choose its formula, and '{entry.Input.Field}' is a {entry.Declared!.Type} field, whose text is its formatted value, so equal values can read as different text (a Decimal keeps its scale: 1 and 1.00 differ). Declare '{entry.Input.Field}' as a Text, Symbol or Identifier field."));
        return [.. beside, .. terms, .. selectors];
    }

    private static ResolvedRead? Column(string name, IReadOnlySet<string> listed) =>
        listed.Contains(name) ? new ResolvedRead(ReadSource.Column, name, null) : null;

    private static ResolvedRead? Field(string name, FieldSchema schema) =>
        schema.TryGet(name, out var field) ? new ResolvedRead(ReadSource.Field, name, field) : null;
}
