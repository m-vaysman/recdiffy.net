using RecDiffy.Results;
using RecDiffy.Rules;
using System.Security.Cryptography;
using System.Text;

namespace RecDiffy;

// The hash of a profile of format version 2 is the hash of what the engine will run, not of the text: the compiled plan
// (CompiledProfile.Plan), the declared fields, how each side's text is read, and the format version. Two texts that compile
// to the same plan hash the same, whatever their member order, white space, or defaulted members. A text that compiles
// to another plan hashes differently. The profile id and version are names for people; they are not part of what runs, so
// they are not part of this hash. The hash of a version 1 profile is not computed here and does not change.
// What each condition, rule argument and attribution reads is part of what runs, so each read the plan records adds a line.
// Only a version 2 plan records reads, so the lines of a version 1 plan are the ones it always had.
internal static class PlanHash
{
    public static CompiledProfile ForVersion2(CompiledProfile compiled) =>
        compiled.FormatVersion is 2
            ? new CompiledProfile(compiled.ProfileId, compiled.Version, compiled.FormatVersion, Of(compiled), compiled.Document, compiled.LeftRules, compiled.RightRules)
            {
                Reading = compiled.Reading,
                Attributions = compiled.Attributions,
                Reads = compiled.Reads,
            }
            : compiled;

    public static string Of(CompiledProfile compiled) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Canonical(compiled)))).ToLowerInvariant();

    public static string Canonical(CompiledProfile compiled) => Delimited.Concat('\n', Lines(compiled));

    private static IEnumerable<string> Lines(CompiledProfile compiled)
    {
        var plan = compiled.Plan;
        var document = compiled.Document;
        yield return Line("format", Text(compiled.FormatVersion));
        foreach (var field in document.Fields.OrderBy(field => field.Name, StringComparer.Ordinal))
            yield return Line("field", field.Name, field.Type.ToString(), field.Role.ToString(), Text(field.Scale));
        yield return Line("midpoint", plan.Midpoint.ToString());
        yield return Line("limits", Text(plan.Limits.MaxGroupSize), Text(plan.Limits.MaxBlockItems), Text(plan.Limits.MaxTargetsPerComponent), Text(plan.Limits.MaxNodesPerTarget));
        foreach (var side in new[] { plan.Left, plan.Right })
        {
            foreach (var line in SideLines(side, compiled))
                yield return line;
        }

        foreach (var path in plan.Paths)
        {
            foreach (var line in PathLines(path))
                yield return line;
        }
    }

    // A side's reading is what the profile declares for it: its own culture, else the run's. A culture nobody declares is the
    // server's, which no hash can hold, so it is written as undeclared. Strict date formats default to true.
    private static IEnumerable<string> SideLines(SidePlan side, CompiledProfile compiled)
    {
        yield return Line("side", side.Name, side.RowKey);
        yield return compiled.Reading.TryGetValue(side.Name, out var reading)
            ? Line("reading", side.Name, reading.Origin is CultureOrigin.Server ? "-" : "=" + reading.Culture, reading.StrictDateFormats ? "true" : "false")
            : Line("reading", side.Name, "-", "-");
        yield return side.DeclaredColumns is { } columns
            ? Head("columns", Escape(side.Name), Delimited.Join(',', columns.Order(StringComparer.Ordinal)))
            : Line("columns", side.Name, "-");
        foreach (var rule in side.Rules)
        {
            foreach (var line in RuleLines(side.Name, rule))
                yield return line;
        }

        if (side.Lifecycle is { } lifecycle)
            yield return Line("lifecycle", side.Name, lifecycle.ActionField, lifecycle.TargetField, lifecycle.ScopeField, lifecycle.CorrTarget);
        foreach (var package in side.Packages)
        {
            yield return Head("package", Escape(side.Name), Escape(package.LinkField), Escape(package.RoleField), Delimited.Join(',', package.RequiredRoles.Order(StringComparer.Ordinal)));
            foreach (var aggregator in package.Aggregators.OrderBy(aggregator => aggregator.Field, StringComparer.Ordinal))
                yield return Line("aggregate", side.Name, aggregator.Field, aggregator.Kind.ToString(), aggregator.Role, aggregator.OtherRole);
        }
    }

    private static IEnumerable<string> RuleLines(string side, RulePlan rule)
    {
        yield return Line("rule", side, rule.RuleId, rule.Phase.ToString());
        if (When("when", rule.Condition) is { } when)
            yield return when;
        if (rule.ConditionRead is { } conditionRead)
            yield return ReadLine("when-read", null, conditionRead);
        foreach (var read in rule.Reads ?? [])
            yield return ReadLine("read", read.Argument, read.Read);
        if (rule is not { WritesType: null, WritesNumber: null })
            yield return Line("writes", rule.WritesType?.ToString(), rule.WritesNumber?.ToString());
        foreach (var pair in rule.Call.Strings.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            yield return Line("arg", pair.Key, pair.Value);
        foreach (var pair in rule.Call.Lists.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            yield return Head("list", Escape(pair.Key), Delimited.Join(',', pair.Value));
        foreach (var pair in rule.Call.Maps.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            yield return Delimited.Concat('|', [Escape("map"), Escape(pair.Key), .. pair.Value.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => Delimited.Join('=', [entry.Key, entry.Value]))]);
    }

    private static IEnumerable<string> PathLines(PathPlan path)
    {
        yield return path.Route.EqualsNumber is null
            ? Line("path", path.Id, path.Route.Rule, path.Route.Field, path.Route.EqualsValue)
            : Line("path", path.Id, path.Route.Rule, path.Route.Field, path.Route.EqualsValue, "number");
        if (path.RouteRead is { } routeRead)
            yield return ReadLine("route-read", null, routeRead);
        foreach (var pass in path.Passes)
        {
            yield return Line("pass", pass.Id, pass.Pass, pass.Many?.ToString(), Text(pass.MaxGroupSize));
            yield return Head("key", Delimited.Join(',', pass.Key));
            yield return Head("block", Delimited.Join(',', pass.Block));
            yield return Head("conserve", Delimited.Join(',', pass.Conserve));
            foreach (var tolerance in pass.ConserveTolerance.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                yield return Line("conserveTolerance", tolerance.Key, Money(tolerance.Value));
            yield return Head("bucket", Delimited.Join(',', pass.BucketFields));
        }

        foreach (var compared in path.Compared)
        {
            var tolerance = compared.Tolerance;
            yield return Line("compare", compared.Field.Name, tolerance.Kind, Money(tolerance.Absolute), Money(tolerance.Relative), tolerance.Attributed, tolerance.Days is { } days ? Text(days) : "", compared.Attribution);
            if (When("tolerance-when", tolerance.When) is { } toleranceWhen)
                yield return toleranceWhen;
            if (When("applicable", compared.ApplicableWhen) is { } applicable)
                yield return applicable;
            if (compared.Combine is { } combine)
                yield return Line("combine", compared.Field.Name, combine);
            if (compared.ToleranceWhenRead is { } toleranceWhenRead)
                yield return ReadLine("tolerance-when-read", null, toleranceWhenRead);
            if (compared.ApplicableWhenRead is { } applicableRead)
                yield return ReadLine("applicable-read", null, applicableRead);
            foreach (var input in compared.AttributionInputs ?? [])
                yield return ReadLine("input", input.Role.ToString(), input.Read);
        }
    }

    // An empty operand is a blank check, so it is written apart from a missing one. An in list is a set. An operand the profile
    // wrote as a number is written apart from text of the same digits, and 100 and 100.00 are one number.
    private static string? When(string label, WhenClause? when) =>
        when is null
            ? null
            : Delimited.Concat('|', [
                Escape(label),
                Escape(when.Field),
                Operand(when.EqualsValue, when.Numbers?.EqualsValue),
                Operand(when.NotEquals, when.Numbers?.NotEquals),
                when.In switch
                {
                    null => "",
                    [] => @"\-",
                    var values => Delimited.Concat(',', values
                        .Select((value, index) => (Value: value, Number: TypedWhen.NumberAt(when.Numbers?.In, index)))
                        .OrderBy(item => item.Value, StringComparer.Ordinal)
                        .ThenBy(item => item.Number is not null)
                        .Select(item => Operand(item.Value, item.Number))),
                },
            ]);

    // Escape doubles every backslash, so a backslash followed by N stands for nothing else.
    private static string Operand(string? value, decimal? number) => (value, number) switch
    {
        (_, { } numeric) => @"\N" + OperandNumbers.Text(numeric),
        (null, _) => "",
        ("", _) => @"\0",
        _ => Escape(value),
    };

    // One read: the argument or role that names it, whether it is a column or a field, its name, and the field's type and scale.
    private static string ReadLine(string label, string? qualifier, ReadPlan read) =>
        Line(label, qualifier, read.Source.ToString(), read.Name, read.Type?.ToString(), read.Scale is { } scale ? Text(scale) : "");

    private static string Escape(string value) => Delimited.Escape(value);

    private static string Head(string label, params string[] escapedParts) =>
        Delimited.Concat('|', [Escape(label), .. escapedParts]);

    private static string Line(params string?[] parts) => Delimited.Join('|', parts.Select(part => part ?? ""));

    private static string Text(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string Money(decimal? value) => value?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
}
