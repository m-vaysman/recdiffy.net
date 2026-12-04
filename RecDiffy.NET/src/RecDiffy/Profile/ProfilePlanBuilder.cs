using RecDiffy.Rules;
using System.Collections.Immutable;
using System.Reflection;

namespace RecDiffy;

// The plan is read from the compiled model: the rules that were built, the document's consolidation, and the engine's own
// diff plan. A pass's defaults repeat the two lines of CascadeMatcher that apply them (Create and Key).
internal static class ProfilePlanBuilder
{
    private static readonly string[] SharedRefKey = ["Counterparty", "TradeRef"];

    // The assemblies that ship the rules whose column parameters SourceColumnCheck knows.
    private static readonly string[] ShippedAssemblies = [typeof(ProfilePlanBuilder).Assembly.GetName().Name!, "RecDiffy.RulePacks.Trading"];

    public static ProfilePlan From(CompiledProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var document = profile.Document;
        return new ProfilePlan(
            SideOf(profile, "left", profile.LeftRules, profile.Reads?.Left),
            SideOf(profile, "right", profile.RightRules, profile.Reads?.Right),
            [.. document.Paths.Select((path, index) => Path(profile, path, profile.Reads?.Paths[index]))],
            document.Midpoint,
            document.Limits);
    }

    private static SidePlan SideOf(CompiledProfile profile, string name, IReadOnlyList<CompiledRule> rules, ImmutableArray<RuleReads>? reads)
    {
        var document = profile.Document;
        var consolidation = document.Consolidation.TryGetValue(name, out var found) ? found : null;
        return new SidePlan(
            name,
            document.SourceKeys.GetValueOrDefault(name) ?? "",
            document.SourceColumns.TryGetValue(name, out var columns) ? [.. columns] : null,
            [.. rules.Select((rule, index) => Rule(rule, reads?[index]))],
            consolidation?.Lifecycle is { } lifecycle ? new ConsolidationLifecycle(lifecycle.ActionField, lifecycle.TargetField, lifecycle.ScopeField, lifecycle.CorrPointsAt) : null,
            [.. (consolidation?.Packages ?? []).Select(Package)]);
    }

    private static RulePlan Rule(CompiledRule compiled, RuleReads? reads)
    {
        var rule = compiled.Rule;
        var call = compiled.Call ?? new RuleCall(rule.RuleId, compiled.When, ImmutableDictionary<string, string>.Empty, ImmutableDictionary<string, IReadOnlyList<string>>.Empty, ImmutableDictionary<string, IReadOnlyDictionary<string, string>>.Empty);
        return new RulePlan(
            rule.RuleId,
            rule.Phase,
            compiled.When,
            [.. rule.Writes.Select(field => field.Name)],
            FieldsRead(rule, reads),
            ColumnsRead(rule, call, reads),
            call)
        {
            ConditionRead = reads?.Condition?.Read.Plan,
            Reads = reads?.Reads is { } declared ? [.. declared.Select(read => new RuleReadPlan(read.Argument, read.Read.Plan))] : null,
            WritesType = reads?.WritesType,
            WritesNumber = reads?.WritesNumber,
        };
    }

    private static IReadOnlyList<string> FieldsRead(INormalizationRule rule, RuleReads? reads) =>
        reads?.Reads is { } resolved
            ? [.. rule.Reads.Select(field => field.Name).Concat(resolved.Where(read => read.Read.Source is ReadSource.Field).Select(read => read.Read.Name)).Distinct(StringComparer.Ordinal)]
            : [.. rule.Reads.Select(field => field.Name)];

    private static KnownNames ColumnsRead(INormalizationRule rule, RuleCall call, RuleReads? reads) =>
        (Shipped(rule), reads) switch
        {
            (false, _) => KnownNames.Unknown,
            (true, { Reads: { } resolved }) => KnownNames.Of(
                resolved.Select(read => read.Read).Concat(reads.Condition is { } condition ? [condition.Read] : [])
                    .Where(read => read.Source is ReadSource.Column)
                    .Select(read => read.Name)
                    .Distinct(StringComparer.Ordinal)),
            _ => KnownNames.Of(SourceColumnCheck.ColumnReferences(call).Select(reference => reference.Column).Distinct(StringComparer.Ordinal)),
        };

    private static bool Shipped(INormalizationRule rule) =>
        ShippedAssemblies.Contains(rule.GetType().Assembly.GetName().Name, StringComparer.Ordinal);

    private static ConsolidationPackage Package(PackagePlan package) => new(
        package.LinkField,
        package.RoleField,
        [.. package.RequiredRoles],
        [.. package.Aggregates.Select(aggregate => new ConsolidationAggregator(aggregate.Field, Kind(aggregate.Kind), aggregate.Role, aggregate.OtherRole))]);

    private static AggregatorKind Kind(AggregateKind kind) => kind switch
    {
        AggregateKind.Same => AggregatorKind.Same,
        AggregateKind.Sum => AggregatorKind.Sum,
        AggregateKind.FromRole => AggregatorKind.FromRole,
        AggregateKind.DifferenceByRole => AggregatorKind.DifferenceByRole,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown aggregator kind."),
    };

    private static PathPlan Path(CompiledProfile profile, PathDeclaration path, PathReads? reads) => new(
        path.Id,
        path.Route,
        [.. path.Passes.Select(pass => Pass(pass, profile.Document.Limits))],
        [.. DiffPlan.From(path, profile.Document.Fields, profile.Document.Midpoint, profile.Attributions).Steps
            .Select(step => Compared(step, reads?.Compared.GetValueOrDefault(step.Field.Name)))])
    {
        RouteRead = reads?.Route?.Plan,
    };

    private static ComparedFieldPlan Compared(DiffStep step, ComparedReads? reads) => new(
        step.Field,
        step.Tolerance ?? new ToleranceDeclaration("Exact", null, null, null, null),
        step.ApplicableWhen,
        step.Attribution)
    {
        Combine = step.Combine,
        ApplicableWhenRead = reads?.ApplicableWhen?.Plan,
        ToleranceWhenRead = reads?.ToleranceWhen?.Plan,
        AttributionInputs = reads?.Inputs is { } inputs ? [.. inputs.Select(input => new AttributionInputPlan(input.Role, input.Read.Plan))] : null,
    };

    private static PassPlan Pass(PassDeclaration pass, SearchLimits limits)
    {
        var isGroup = pass.Pass is "match.groupSum";
        var key = (pass.Pass, pass.Key) switch
        {
            ("match.sharedRef", { Count: 0 }) => SharedRefKey,
            _ when isGroup => [],
            _ => pass.Key,
        };
        return new PassPlan(
            pass.Id,
            pass.Pass,
            [.. key],
            isGroup ? [.. pass.Block] : [],
            isGroup ? [.. pass.Conserve] : [],
            isGroup ? (pass.Many is "right" ? Side.Right : Side.Left) : null,
            isGroup ? [.. pass.Block] : [.. key],
            pass.Pass is "match.sharedRef" ? limits.MaxGroupSize : pass.MaxGroupSize ?? limits.MaxGroupSize)
        {
            ConserveTolerance = ConserveTolerances.Declared(pass).ToImmutableDictionary(StringComparer.Ordinal),
        };
    }
}
