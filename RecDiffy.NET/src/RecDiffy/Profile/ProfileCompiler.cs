using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

internal static class ProfileCompiler
{
    // server is the culture a side that declares none is read with, for every run of the compiled profile.
    public static CompileOutcome Compile(ProfileDocument document, RuleRegistry registry, CultureInfo server)
    {
        var formatErrors = document.FormatVersion is 1 or 2
            ? []
            : new[] { new ProfileError("UnsupportedFormat", $"formatVersion {document.FormatVersion.ToInvariant()} is not accepted.") };
        var duplicateErrors = document.Fields
            .GroupBy(field => field.Name, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => new ProfileError("DuplicateField", $"Field '{group.Key}' is declared more than once."))
            .ToArray();
        var scaleErrors = document.Fields
            .Where(field => field.Scale is < 0 or > 28)
            .Select(field => new ProfileError("InvalidParameter", $"Field '{field.Name}' scale {field.Scale.ToInvariant()} is outside 0..28."))
            .ToArray();
        // ToImmutableDictionary throws on a repeated name, so DuplicateField has to be returned before FieldSchema is built.
        if (duplicateErrors.Length > 0)
            return new CompileOutcome(null, [.. formatErrors, .. duplicateErrors, .. scaleErrors, .. StrictProfile.EarlyErrors(document)]);

        var schema = new FieldSchema(document.Fields);
        var readings = SideReadings.Resolve(document, server);
        var sideNames = document.Normalization.Count == 0
            ? []
            : document.Normalization.Keys.Concat(["left", "right"]).Distinct(StringComparer.Ordinal);
        var sides = sideNames.ToImmutableDictionary(
            name => name,
            name => CompileSide(name, document.Normalization.GetValueOrDefault(name) ?? new NormalizationSide([], [], [], []), schema, Settings(document.Midpoint, readings, name, document.FormatVersion is 2) with { Columns = StrictProfile.Columns(document, name) }, registry),
            StringComparer.Ordinal);
        var pathErrors = ValidatePaths(document, schema, sides);
        var packageErrors = ValidatePackages(document);
        var consolidationErrors = ValidateConsolidation(document, schema);
        var conditionErrors = ValidateConditions(document);
        var attributionErrors = AttributionValidation.Validate(document, schema, registry.Attributions);
        var columnErrors = SourceColumnCheck.Validate(document);
        var reads = StrictProfile.Reads(document, registry, sides);
        ProfileError[] errors = [.. formatErrors, .. duplicateErrors, .. scaleErrors, .. readings.Errors, .. sides.Values.SelectMany(side => side.Errors), .. pathErrors, .. packageErrors, .. consolidationErrors, .. conditionErrors, .. attributionErrors, .. columnErrors, .. StrictProfile.Errors(document, registry, sides), .. reads.Errors];
        return errors.Length == 0
            ? new CompileOutcome(
                PlanHash.ForVersion2(new CompiledProfile(document.ProfileId, document.Version, document.FormatVersion, Hash(document), document, Conditioned(SideRules(sides, "left"), reads.Contract?.Left, document.FormatVersion), Conditioned(SideRules(sides, "right"), reads.Contract?.Right, document.FormatVersion))
                {
                    Reading = readings.Sides.ToImmutableDictionary(pair => pair.Key, pair => pair.Value.Stamp(), StringComparer.Ordinal),
                    Attributions = registry.Attributions,
                    Reads = reads.Contract,
                }),
                [])
            : new CompileOutcome(null, errors);
    }

    // A side whose culture failed to resolve compiles with invariant settings, so its other errors are still reported.
    private static RuleSettings Settings(MidpointMode midpoint, ReadingOutcome readings, string side, bool version2) =>
        readings.Sides.TryGetValue(side, out var reading)
            ? new RuleSettings(midpoint, reading.Culture, reading.StrictDateFormats) { RefuseBeyondScale = version2 }
            : RuleSettings.Invariant(midpoint) with { RefuseBeyondScale = version2 };

    private static SideCompilation CompileSide(string side, NormalizationSide normalization, FieldSchema schema, RuleSettings settings, RuleRegistry registry) =>
        Phases(normalization).Aggregate(SideCompilation.Empty, (state, phase) =>
            phase.Calls.Aggregate(state, (current, call) => current.Accept(side, phase.Name, phase.Phase, call, schema, settings, registry)));

    private static IEnumerable<(string Name, RulePhase Phase, IReadOnlyList<RuleCall> Calls)> Phases(NormalizationSide normalization) =>
    [
        ("identify", RulePhase.Identify, normalization.Identify),
        ("parse", RulePhase.Parse, normalization.Parse),
        ("derive", RulePhase.Derive, normalization.Derive),
        ("validate", RulePhase.Validate, normalization.Validate),
    ];

    private static IEnumerable<ProfileError> ValidatePackages(ProfileDocument document) =>
        document.Consolidation.SelectMany(pair => pair.Value.Packages.SelectMany(package => package.Aggregates.SelectMany(aggregate =>
            NamedRoles(aggregate).Where(role => package.RequiredRoles.Contains(role, StringComparer.Ordinal) is false).Select(role =>
                new ProfileError("InvalidParameter", $"{pair.Key} aggregator '{aggregate.Field}' names role '{role}', which is not in requiredRoles.")))));

    private static IEnumerable<string> NamedRoles(FieldAggregate aggregate) => aggregate.Kind switch
    {
        AggregateKind.FromRole when aggregate.Role is not null => [aggregate.Role],
        AggregateKind.DifferenceByRole => new[] { aggregate.Role, aggregate.OtherRole }.OfType<string>(),
        _ => [],
    };

    // Every field consolidation reads must be declared. Sum and DifferenceByRole do arithmetic, so they need a Decimal
    // field (spec v3 §3.1, §9.3; #223).
    private static IEnumerable<ProfileError> ValidateConsolidation(ProfileDocument document, FieldSchema schema) =>
        document.Consolidation.OrderBy(pair => pair.Key, StringComparer.Ordinal).SelectMany(pair => ValidateConsolidationSide(pair.Key, pair.Value, schema));

    private static IEnumerable<ProfileError> ValidateConsolidationSide(string side, ConsolidationSide plan, FieldSchema schema)
    {
        (string Setting, string Field)[] lifecycle = plan.Lifecycle is { } life
            ? [("lifecycle action", life.ActionField), ("lifecycle target", life.TargetField), ("lifecycle scope", life.ScopeField)]
            : [];
        var packages = plan.Packages.SelectMany(package => (IEnumerable<(string Setting, string Field)>)[("package link", package.LinkField), ("package role", package.RoleField)]);
        var undeclared = lifecycle.Concat(packages)
            .Where(setting => schema.TryGet(setting.Field, out _) is false)
            .Select(setting => new ProfileError("UnknownField", $"{side} {setting.Setting} names unknown field '{setting.Field}'."));
        var aggregates = plan.Packages.SelectMany(package => package.Aggregates).SelectMany(aggregate => ValidateAggregate(side, aggregate, schema));
        return [.. undeclared, .. aggregates];
    }

    private static IEnumerable<ProfileError> ValidateAggregate(string side, FieldAggregate aggregate, FieldSchema schema) =>
        schema.TryGet(aggregate.Field, out var declaration) switch
        {
            false => [new ProfileError("UnknownField", $"{side} aggregator names unknown field '{aggregate.Field}'.")],
            true when aggregate is { Kind: AggregateKind.Sum or AggregateKind.DifferenceByRole } && declaration is { Type: not FieldType.Decimal } =>
                [new ProfileError("InvalidParameter", $"{side} aggregator {aggregate.Kind} on '{aggregate.Field}' needs a Decimal field, not a {declaration.Type} field.")],
            true when aggregate is { Kind: AggregateKind.DifferenceByRole, OtherRole: null } =>
                [new ProfileError("MissingParameter", $"{side} aggregator DifferenceByRole on '{aggregate.Field}' requires two roles.")],
            _ => [],
        };

    // A condition needs an operand, and an in list needs a value (spec v3 §9.3; #219). An empty text operand is a blank
    // check, because a blank cell is data (§7.5), so it stays valid. Two operands in one clause are rejected: the matcher
    // would read one of them, in the order equals, notEquals, in, and drop the other with no sign (#339).
    private static IEnumerable<ProfileError> ValidateConditions(ProfileDocument document)
    {
        var rules = document.Normalization.OrderBy(pair => pair.Key, StringComparer.Ordinal).SelectMany(pair =>
            Phases(pair.Value).SelectMany(phase => phase.Calls.Select(call => (Where: $"{pair.Key}.{call.Rule} when", call.When))));
        var diffs = document.Paths.SelectMany(path => (path.Diff?.Fields ?? ImmutableDictionary<string, FieldDiffDeclaration>.Empty)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .SelectMany(pair => (IEnumerable<(string Where, WhenClause? When)>)
            [
                ($"Path '{path.Id}' applicableWhen for '{pair.Key}'", pair.Value.ApplicableWhen),
                ($"Path '{path.Id}' tolerance when for '{pair.Key}'", pair.Value.Tolerance.When),
            ]));
        return rules.Concat(diffs).SelectMany(site => site.When switch
        {
            { EqualsValue: null, NotEquals: null, In: null } clause =>
                [new ProfileError("MissingParameter", $"{site.Where} on '{clause.Field}' needs equals, notEquals or in.")],
            { In: [] } clause => [new ProfileError("MissingParameter", $"{site.Where} on '{clause.Field}' has an empty in list.")],
            { EqualsValue: { }, NotEquals: { }, In: { } } clause =>
                TwoOperands(site.Where, clause, "equals, notEquals and in"),
            { EqualsValue: { }, NotEquals: { } } clause =>
                TwoOperands(site.Where, clause, "equals and notEquals"),
            { EqualsValue: { }, In: { } } clause =>
                TwoOperands(site.Where, clause, "equals and in"),
            { NotEquals: { }, In: { } } clause =>
                TwoOperands(site.Where, clause, "notEquals and in"),
            _ => (IEnumerable<ProfileError>)[],
        });
    }

    private static ProfileError[] TwoOperands(string where, WhenClause clause, string operands) =>
        [new ProfileError(ProfileProblemCodes.MultipleOperands, $"{where} on '{clause.Field}' declares {operands}, so the rest would be ignored. Give exactly one operand.")];

    // 16 is the hard cap on the profile and on each pass, in front of a subset walk that branches on the group.
    private static IReadOnlyList<ProfileError> ValidatePaths(ProfileDocument document, FieldSchema schema, IReadOnlyDictionary<string, SideCompilation> sides)
    {
        var missingPaths = document.Paths.Count == 0
            ? new[] { new ProfileError("MissingParameter", "paths must contain a route.") }
            : [];
        var routeErrors = document.Paths.SelectMany(path => ValidateRoute(path, schema, sides));
        var overlap = document.Paths.SelectMany((path, index) => document.Paths.Take(index).Where(earlier => RoutesOverlap(earlier.Route, path.Route)).Select(_ =>
            new ProfileError("OverlappingRoute", $"Path '{path.Id}' overlaps another route.")));
        var passErrors = document.Paths.SelectMany(path => path.Passes.SelectMany(pass => ValidatePass(path, pass, document, schema, sides)));
        var diffErrors = document.Paths.SelectMany(path => (path.Diff?.Fields ?? ImmutableDictionary<string, FieldDiffDeclaration>.Empty).SelectMany(pair =>
            ValidateDiff(path.Id, pair.Key, pair.Value, schema, sides)));
        var limit = document.Limits.MaxGroupSize > 16
            ? new[] { new ProfileError("LimitExceeded", "limits.maxGroupSize exceeds the hard cap of 16.") }
            : [];
        return [.. missingPaths, .. routeErrors, .. overlap, .. passErrors, .. diffErrors, .. limit];
    }

    private static IEnumerable<ProfileError> ValidateRoute(PathDeclaration path, FieldSchema schema, IReadOnlyDictionary<string, SideCompilation> sides) => path.Route.Rule switch
    {
        "route.all" => [],
        "route.byField" when path.Route.Field is null || path.Route.EqualsValue is null =>
            [new ProfileError("MissingParameter", $"Path '{path.Id}' route.byField requires field and equals.")],
        "route.byField" when schema.TryGet(path.Route.Field!, out _) is false =>
            [new ProfileError("UnknownField", $"Path '{path.Id}' route names unknown field '{path.Route.Field}'.")],
        "route.byField" when sides.Values.Any(side => !side.Written.Contains(path.Route.Field!)) =>
            [new ProfileError("FieldNotProduced", $"Path '{path.Id}' routes on '{path.Route.Field}', which a side does not write.")],
        "route.byField" => [],
        _ => [new ProfileError("UnknownRule", $"Route '{path.Route.Rule}' is not registered.")],
    };

    private static IEnumerable<ProfileError> ValidatePass(PathDeclaration path, PassDeclaration pass, ProfileDocument document, FieldSchema schema, IReadOnlyDictionary<string, SideCompilation> sides)
    {
        var unknown = KnownPass(pass.Pass) ? [] : new[] { new ProfileError("UnknownRule", $"Pass '{pass.Pass}' is not registered.") };
        var group = pass.Pass == "match.groupSum" && (pass.Block.Count == 0 || pass.Conserve.Count == 0 || pass.Many is not ("left" or "right"))
            ? new[] { new ProfileError("MissingParameter", $"Pass '{pass.Id}' requires block, conserve, and many.") }
            : [];
        var cap = (pass.MaxGroupSize ?? document.Limits.MaxGroupSize) > 16
            ? new[] { new ProfileError("LimitExceeded", $"Pass '{pass.Id}' maxGroupSize exceeds the hard cap of 16.") }
            : [];
        // A natural or reduced key with no field would give every row the same key (#223). sharedRef has a default key.
        var key = pass is { Pass: "match.naturalKey" or "match.reducedKey", Key.Count: 0 }
            ? new[] { new ProfileError("MissingParameter", $"Pass '{pass.Id}' requires key.") }
            : [];
        var passKeys = pass is { Pass: "match.sharedRef", Key.Count: 0 } ? ["Counterparty", "TradeRef"] : pass.Key;
        var fields = ((string[])[.. passKeys, .. pass.Block, .. pass.Conserve]).SelectMany(field => ValidateKeyField(path.Id, field, schema, sides));
        var conserved = pass.Pass == "match.groupSum"
            ? pass.Conserve.SelectMany(field => schema.TryGet(field, out var declaration) && declaration is { Type: not FieldType.Decimal }
                ? new[] { new ProfileError("InvalidParameter", $"Pass '{pass.Id}' conserves '{field}', which is a {declaration.Type} field. A conserved field must be Decimal.") }
                : [])
            : [];
        return [.. unknown, .. group, .. cap, .. key, .. fields, .. conserved];
    }

    private static bool KnownPass(string pass) => pass switch
    {
        "match.sharedRef" or "match.naturalKey" or "match.groupSum" or "match.reducedKey" => true,
        _ => false,
    };

    // A key field must be written by every side. One side that never writes it fails the path.
    private static IEnumerable<ProfileError> ValidateKeyField(string pathId, string field, FieldSchema schema, IReadOnlyDictionary<string, SideCompilation> sides) =>
        schema.TryGet(field, out var declaration) switch
        {
            false => [new ProfileError("UnknownField", $"Path '{pathId}' names unknown field '{field}'.")],
            true when declaration is { Type: FieldType.Text } or { Role: FieldRole.Text } => [new ProfileError("TextKey", $"Path '{pathId}' uses text field '{field}' as a key.")],
            true when sides.Values.Any(side => !side.Written.Contains(field)) => [new ProfileError("FieldNotProduced", $"Path '{pathId}' keys '{field}', which a side does not write.")],
            _ => [],
        };

    // A compared field must be written by every side, as a key field must (#223).
    private static IEnumerable<ProfileError> ValidateDiff(string pathId, string field, FieldDiffDeclaration diff, FieldSchema schema, IReadOnlyDictionary<string, SideCompilation> sides) =>
        schema.TryGet(field, out var declaration) switch
        {
            false => [new ProfileError("UnknownField", $"Diff field '{field}' is not declared.")],
            true when !ToleranceFits(declaration.Type, diff.Tolerance.Kind) => [new ProfileError("ToleranceMismatch", $"Tolerance '{diff.Tolerance.Kind}' does not fit field '{field}'.")],
            true when sides.Values.Any(side => !side.Written.Contains(field)) => [new ProfileError("FieldNotProduced", $"Path '{pathId}' compares '{field}', which a side does not write.")],
            _ => [],
        };

    private static bool ToleranceFits(FieldType type, string kind) => (type, kind) switch
    {
        (FieldType.Decimal, "Exact" or "Absolute" or "Relative" or "AbsoluteOrRelative" or "Attributed") => true,
        (FieldType.Date, "Exact" or "Days") => true,
        (_, "Exact") => true,
        _ => false,
    };

    // Two byField routes overlap only when the field and the value are both the same.
    // Different fields compile, and the run still gives the row to the earlier path.
    private static bool RoutesOverlap(RouteDeclaration left, RouteDeclaration right) => (left.Rule, right.Rule) switch
    {
        ("route.all", _) or (_, "route.all") => true,
        ("route.byField", "route.byField") => left.Field == right.Field && left.EqualsValue == right.EqualsValue && left.EqualsNumber.HasValue == right.EqualsNumber.HasValue,
        _ => false,
    };

    private static IReadOnlyList<CompiledRule> SideRules(IReadOnlyDictionary<string, SideCompilation> sides, string name) =>
        sides.TryGetValue(name, out var side) ? side.Rules : [];

    // A format version 2 rule runs its condition as the compiled read contract fixed it: its subject, and its operands as typed values.
    // A profile of format version 2 that compiled has a contract for every rule. Anything else is a defect, not a profile with no conditions.
    internal static IReadOnlyList<CompiledRule> Conditioned(IReadOnlyList<CompiledRule> rules, ImmutableArray<RuleReads>? reads, int formatVersion) =>
        (reads, formatVersion) switch
        {
            ({ } contract, _) when contract.Length == rules.Count => [.. rules.Select((rule, index) => rule with { Typed = contract[index].Typed })],
            (_, 2) => throw new InvalidOperationException("A profile of format version 2 compiled without a typed condition for each of its rules: the read contract is missing, or does not hold one entry for each rule."),
            _ => rules,
        };

    private static string Hash(ProfileDocument document) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Canonical(document)))).ToLowerInvariant();

    private static string Canonical(ProfileDocument document) =>
        Delimited.Concat('\n', Lines(document));

    // Field names are sorted. Rule calls and paths stay in profile order, so reordering those changes the hash.
    private static IEnumerable<string> Lines(ProfileDocument document)
    {
        yield return Pipe(Text(document.FormatVersion), document.ProfileId, document.Version, document.Midpoint.ToString());
        foreach (var field in document.Fields.OrderBy(field => field.Name, StringComparer.Ordinal))
            yield return Pipe("field", field.Name, field.Type.ToString(), field.Role.ToString(), Text(field.Scale));
        foreach (var source in document.SourceKeys.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            yield return Pipe("source", source.Key, source.Value);
        // Only a declaring side adds a line, so a profile with no columns member keeps the hash it had before columns existed.
        // An empty list is written apart from an absent one. The order is the declared order, which sets the order of the errors.
        foreach (var declared in document.SourceColumns.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            yield return Delimited.Concat('|', [Delimited.Escape("columns"), Delimited.Escape(declared.Key), Delimited.Join(',', declared.Value)]);
        // Only a declared reading adds a line, so a profile that declares none keeps the hash it had before culture existed.
        if (document is not { Culture: null, StrictDateFormats: null })
            yield return Pipe("reading", "", Declared(document.Culture), Declared(document.StrictDateFormats));
        foreach (var reading in document.SourceReadings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            yield return Pipe("reading", reading.Key, Declared(reading.Value.Culture), Declared(reading.Value.StrictDateFormats));
        yield return Pipe(
            "limits",
            Text(document.Limits.MaxGroupSize),
            Text(document.Limits.MaxBlockItems),
            Text(document.Limits.MaxTargetsPerComponent),
            Text(document.Limits.MaxNodesPerTarget));
        foreach (var side in document.Normalization.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            foreach (var line in Calls(side.Key, "identify", side.Value.Identify))
                yield return line;
            foreach (var line in Calls(side.Key, "parse", side.Value.Parse))
                yield return line;
            foreach (var line in Calls(side.Key, "derive", side.Value.Derive))
                yield return line;
            foreach (var line in Calls(side.Key, "validate", side.Value.Validate))
                yield return line;
        }

        foreach (var path in document.Paths)
        {
            foreach (var line in PathLines(path))
                yield return line;
        }
        foreach (var side in document.Consolidation.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            foreach (var line in ConsolidationLines(side.Key, side.Value))
                yield return line;
        }
    }

    private static IEnumerable<string> Calls(string side, string phase, IReadOnlyList<RuleCall> calls)
    {
        foreach (var call in calls)
        {
            yield return Pipe("rule", side, phase, call.Rule);
            if (When("when", call.When) is { } when)
                yield return when;
            foreach (var pair in call.Strings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                yield return Pipe("arg", pair.Key, pair.Value);
            foreach (var pair in call.Lists.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                yield return Delimited.Concat('|', [Delimited.Escape("list"), Delimited.Escape(pair.Key), Delimited.Join(',', pair.Value)]);
            foreach (var pair in call.Maps.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                yield return MapLine(pair.Key, pair.Value);
        }
    }

    private static IEnumerable<string> PathLines(PathDeclaration path)
    {
        yield return Pipe("path", path.Id, path.Route.Rule, path.Route.Field, path.Route.EqualsValue);
        foreach (var pass in path.Passes)
        {
            yield return Pipe("pass", pass.Id, pass.Pass, pass.Many, Text(pass.MaxGroupSize));
            yield return Head("key", Delimited.Join(',', pass.Key));
            yield return Head("block", Delimited.Join(',', pass.Block));
            yield return Head("conserve", Delimited.Join(',', pass.Conserve));
        }

        if (path.Diff is not { } diff)
            yield break;
        foreach (var pair in diff.Fields.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var tolerance = pair.Value.Tolerance;
            yield return tolerance.Days is { } days
                ? Pipe("diff", pair.Key, tolerance.Kind, Money(tolerance.Absolute), Money(tolerance.Relative), tolerance.Attributed, pair.Value.Attributed, Text(days))
                : Pipe("diff", pair.Key, tolerance.Kind, Money(tolerance.Absolute), Money(tolerance.Relative), tolerance.Attributed, pair.Value.Attributed);
            if (When("tolerance-when", tolerance.When) is { } toleranceWhen)
                yield return toleranceWhen;
            if (When("applicable", pair.Value.ApplicableWhen) is { } applicable)
                yield return applicable;
        }
    }

    private static IEnumerable<string> ConsolidationLines(string side, ConsolidationSide plan)
    {
        yield return Pipe("consolidation", side);
        if (plan.Lifecycle is { } lifecycle)
            yield return Pipe("life", lifecycle.ActionField, lifecycle.TargetField, lifecycle.ScopeField, lifecycle.CorrPointsAt);
        foreach (var package in plan.Packages)
        {
            yield return Delimited.Concat('|', [Delimited.Escape("package"), Delimited.Escape(package.LinkField), Delimited.Escape(package.RoleField), Delimited.Join(',', package.RequiredRoles)]);
            foreach (var aggregate in package.Aggregates.OrderBy(aggregate => aggregate.Field, StringComparer.Ordinal))
                yield return Pipe("agg", aggregate.Field, aggregate.Kind.ToString(), aggregate.Role, aggregate.OtherRole);
        }
    }

    // An empty operand is a blank check, so it is written apart from a missing one. Every other operand is written as
    // before, so a profile with no empty operand keeps its hash (spec v3 §9.3, §10.1; #219).
    private static string? When(string label, WhenClause? when) =>
        when is null
            ? null
            : Delimited.Concat('|', [
                Delimited.Escape(label),
                Delimited.Escape(when.Field),
                Operand(when.EqualsValue),
                Operand(when.NotEquals),
                when.In switch
                {
                    null => "",
                    [] => EmptyList,
                    var values => Delimited.Concat(',', values.Order(StringComparer.Ordinal).Select(Operand)),
                },
            ]);

    // Delimited.Escape never writes a backslash before '0' or '-', so these stand for nothing else.
    private const string EmptyText = @"\0";

    private const string EmptyList = @"\-";

    private static string Operand(string? value) => value switch
    {
        null => "",
        "" => EmptyText,
        _ => Delimited.Escape(value),
    };

    private static string MapLine(string name, IReadOnlyDictionary<string, string> map) =>
        Delimited.Concat('|', [Delimited.Escape("map"), Delimited.Escape(name), .. map.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => Delimited.Join('=', [entry.Key, entry.Value]))]);

    private static string Pipe(params string?[] parts) => Delimited.Join('|', parts.Select(part => part ?? ""));

    private static string Head(string label, string joined) =>
        Delimited.Concat('|', [Delimited.Escape(label), joined]);

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Text(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

    private static string Money(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

    // "-" is undeclared, so an undeclared culture and the invariant culture ("") hash differently.
    private static string Declared(string? culture) => culture is null ? "-" : "=" + culture;

    private static string Declared(bool? strict) => strict switch
    {
        null => "-",
        true => "true",
        false => "false",
    };
}

internal sealed record CompileOutcome(CompiledProfile? Profile, IReadOnlyList<ProfileError> Errors);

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

internal sealed record WriteSite(string Rule, WhenClause? When);

internal sealed record CompiledRule(INormalizationRule Rule, WhenClause? When, RuleCall? Call = null)
{
    // Profile format version 2: the condition with its subject and operands fixed at compile. Null when the rule has none, and in format version 1.
    public TypedWhen? Typed { get; init; }

    public string? Source => Call?.Strings.GetValueOrDefault("from");
}

public sealed class CompiledProfile
{
    private readonly Lazy<ProfilePlan> _plan;

    internal CompiledProfile(
        string profileId,
        string version,
        int formatVersion,
        string hash,
        ProfileDocument document,
        IReadOnlyList<CompiledRule> leftRules,
        IReadOnlyList<CompiledRule> rightRules)
    {
        ArgumentNullException.ThrowIfNull(profileId);
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(hash);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(leftRules);
        ArgumentNullException.ThrowIfNull(rightRules);
        ProfileId = profileId;
        Version = version;
        FormatVersion = formatVersion;
        Hash = hash;
        Document = document;
        LeftRules = leftRules;
        RightRules = rightRules;
        _plan = new Lazy<ProfilePlan>(() => ProfilePlanBuilder.From(this));
    }

    public string ProfileId { get; }

    public string Version { get; }

    public int FormatVersion { get; }

    public string Hash { get; }

    public ProfileDocument Document { get; }

    /// <summary>What the reader ignored when it read the profile text: <see cref="ProfileDocument.Diagnostics"/> of <see cref="Document"/>.</summary>
    public IReadOnlyList<ProfileDiagnostic> Diagnostics => Document.Diagnostics;

    /// <summary>How each side's text is read, resolved once at compile and keyed by side name (<c>left</c>, <c>right</c>).</summary>
    public IReadOnlyDictionary<string, SideReading> Reading { get; internal init; } = ImmutableDictionary<string, SideReading>.Empty;

    internal AttributionRegistry Attributions { get; init; } = AttributionRegistry.Empty;

    // Format version 2: what every condition, rule argument and attribution reads, decided at compile. Null in format version 1.
    internal ReadContract? Reads { get; init; }

    /// <summary>What this profile will run, read from the compiled model: each side's rules, consolidation and declared columns, and each path's passes and compared fields.</summary>
    public ProfilePlan Plan => _plan.Value;

    internal IReadOnlyList<CompiledRule> LeftRules { get; }

    internal IReadOnlyList<CompiledRule> RightRules { get; }
}
