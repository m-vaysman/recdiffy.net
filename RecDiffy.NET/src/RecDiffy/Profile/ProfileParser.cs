using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;

namespace RecDiffy;

internal static class ProfileParser
{
    // The side names a run reads: left and right, the names of the Side enum in profile spelling.
    private static readonly string[] SideNames = [.. Enum.GetNames<Side>().Select(name => name.ToLowerInvariant())];

    // Only JsonException becomes InvalidJson. A wrong JSON type after the root is accepted throws from the reader.
    // Every read goes through a ProfileNode, which records what the reader asked for, so that what it never asked for,
    // and what it could not use, is reported as the document's Diagnostics. Nothing it reports changes what is read.
    public static ProfileDocument Parse(string json)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new ProfileCompileException([new ProfileError("InvalidJson", exception.Message)]);
        }

        using (document)
        {
            var log = new ProfileReadLog();
            try
            {
                return Read(document, log);
            }
            catch (Exception exception) when (StrictReading.Refuses(exception, document.RootElement))
            {
                throw StrictReading.Refusal(exception, log);
            }
        }
    }

    private static ProfileDocument Read(JsonDocument document, ProfileReadLog log)
    {
        var root = log.Root(document.RootElement);
        var errors = root.Kind == JsonValueKind.Object
            ? ImmutableList<ProfileError>.Empty
            : ImmutableList.Create(new ProfileError("InvalidJson", "Profile root must be an object."));
        if (errors.Count > 0)
            throw new ProfileCompileException(errors);

        errors = errors
            .AddRange(Require(root, "formatVersion"))
            .AddRange(Require(root, "profileId"))
            .AddRange(Require(root, "version"))
            .AddRange(root.TryGet("fields", out _) ? [] : [new ProfileError("MissingParameter", "fields is required.")])
            .AddRange(root.TryGet("paths", out _) ? [] : [new ProfileError("MissingParameter", "paths is required.")]);
        if (errors.Count > 0)
            throw new ProfileCompileException(errors);

        var formatVersion = root.Get("formatVersion").Element.GetInt32();
        var read = new ProfileDocument
        {
            FormatVersion = formatVersion,
            ProfileId = root.Get("profileId").Text(),
            Version = root.Get("version").Text(),
            Midpoint = ReadMidpoint(root),
            Fields = ReadFields(root),
            Normalization = ReadNormalization(root, formatVersion is 2),
            Paths = ReadPaths(root),
            SourceKeys = ReadSourceKeys(root),
            Limits = ReadLimits(root),
            Consolidation = ReadConsolidation(root),
            Culture = ReadCulture(root, "culture"),
            StrictDateFormats = ReadStrictDateFormats(root, "strictDateFormats"),
            SourceReadings = ReadSourceReadings(root).ToImmutableDictionary(StringComparer.Ordinal),
            SourceColumns = ReadSourceColumns(root),
        };
        return StrictReading.Finish(read, log, document.RootElement);
    }

    private static string? ReadCulture(ProfileNode element, string location) =>
        element.TryGet("culture", out var culture) switch
        {
            false => null,
            true when culture.Kind is JsonValueKind.String => culture.Element.GetString(),
            true => throw new ProfileCompileException([new ProfileError("InvalidParameter", $"{location} must be a culture name such as \"de-DE\", or \"\" for invariant.")]),
        };

    private static bool? ReadStrictDateFormats(ProfileNode element, string location) =>
        element.TryGet("strictDateFormats", out var strict) switch
        {
            false => null,
            true when strict.Kind is JsonValueKind.True or JsonValueKind.False => strict.Element.GetBoolean(),
            true => throw new ProfileCompileException([new ProfileError("InvalidParameter", $"{location} must be true or false.")]),
        };

    // A side name other than left and right is read as data and never run: the run has only the two sides.
    private static (string Name, ProfileNode Value)[] Sides(ProfileNode node, string? unknownCode = null)
    {
        var members = node.Members(unknownCode).ToArray();
        foreach (var (name, value) in members.Where(member => SideNames.Contains(member.Name, StringComparer.Ordinal) is false))
            value.Note(ProfileDiagnosticCodes.UnknownSide, $"is a side named '{name}'. A run reads only left and right, so it is never used.");
        return members;
    }

    private static Dictionary<string, SourceReading> ReadSourceReadings(ProfileNode root) =>
        root.TryGetOfKind("sources", JsonValueKind.Object, "an object", "not written", out var sources)
            ? Sides(sources)
                .Select(property => (Side: property.Name, Reading: new SourceReading(
                    ReadCulture(property.Value, $"sources.{property.Name}.culture"),
                    ReadStrictDateFormats(property.Value, $"sources.{property.Name}.strictDateFormats"))))
                .Where(pair => pair.Reading is not { Culture: null, StrictDateFormats: null })
                .ToDictionary(pair => pair.Side, pair => pair.Reading, StringComparer.Ordinal)
            : new Dictionary<string, SourceReading>(StringComparer.Ordinal);

    // A side that has a columns member declares its columns, even when the list is empty. A side without one declares none.
    private static ImmutableDictionary<string, IReadOnlyList<string>> ReadSourceColumns(ProfileNode root) =>
        root.TryGetOfKind("sources", JsonValueKind.Object, "an object", "not written", out var sources)
            ? Sides(sources)
                .Where(property => property.Value.Kind is JsonValueKind.Object && property.Value.TryGet("columns", out _))
                .ToImmutableDictionary(
                    property => property.Name,
                    property => ReadColumns(property.Value.Get("columns"), $"sources.{property.Name}.columns"),
                    StringComparer.Ordinal)
            : ImmutableDictionary<string, IReadOnlyList<string>>.Empty.WithComparers(StringComparer.Ordinal);

    private static IReadOnlyList<string> ReadColumns(ProfileNode columns, string location) =>
        columns is { Kind: JsonValueKind.Array } && columns.Element.EnumerateArray().All(item => item.ValueKind is JsonValueKind.String)
            ? [.. columns.Element.EnumerateArray().Select(item => item.GetString() ?? "")]
            : throw new ProfileCompileException([new ProfileError("InvalidParameter", $"{location} must be an array of column names (strings).")]);

    private static IEnumerable<ProfileError> Require(ProfileNode element, string name) =>
        element.TryGet(name, out _) ? [] : [new ProfileError("MissingParameter", $"{name} is required.")];

    // A missing rounding block is ToEven.
    private static MidpointMode ReadMidpoint(ProfileNode root) =>
        root.TryGet("rounding", out var rounding) && rounding.TryGet("midpoint", out var midpoint)
            ? midpoint.Element.GetString() switch
            {
                "AwayFromZero" => MidpointMode.AwayFromZero,
                "ToEven" => MidpointMode.ToEven,
                var other => throw new ProfileCompileException([new ProfileError("InvalidParameter", $"Unknown midpoint '{other}'.")]),
            }
            : MidpointMode.ToEven;

    private static IReadOnlyList<FieldDeclaration> ReadFields(ProfileNode root) =>
        [.. root.Get("fields").Items().Select(ReadField)];

    private static FieldDeclaration ReadField(ProfileNode field) => new(
        field.Get("name").Text(),
        ParseEnum<FieldType>(field.Get("type"), "type"),
        ParseEnum<FieldRole>(field.Get("role"), "role"),
        field.TryGet("scale", out var scale) ? scale.Element.GetInt32() : 0);

    // The match is case-sensitive. "decimal" is rejected; the name has to be Decimal.
    // TryParse also takes a number such as "1", and a comma list such as "Decimal, Text", which it reads as a value. That is
    // accepted as before, and reported.
    private static TEnum ParseEnum<TEnum>(ProfileNode node, string name) where TEnum : struct, Enum
    {
        var text = node.Element.GetString();
        var parsed = Enum.TryParse<TEnum>(text, out var value)
            ? value
            : throw new ProfileCompileException([new ProfileError("InvalidParameter", $"Unknown {name} '{text}'.")]);
        if (Enum.GetNames<TEnum>().Contains(text, StringComparer.Ordinal) is false)
            node.Note(ProfileDiagnosticCodes.LenientEnum, $"is '{text}', which the reader accepts as {parsed}. Write the exact member name.");
        return parsed;
    }

    private static IReadOnlyDictionary<string, NormalizationSide> ReadNormalization(ProfileNode root, bool typed) =>
        root.TryGetOfKind("normalization", JsonValueKind.Object, "an object", "not written", out var normalization)
            ? Sides(normalization, ProfileDiagnosticCodes.UnknownPhase).ToImmutableDictionary(
                property => property.Name,
                property => new NormalizationSide(
                    ReadRules(property.Value, "identify", typed),
                    ReadRules(property.Value, "parse", typed),
                    ReadRules(property.Value, "derive", typed),
                    ReadRules(property.Value, "validate", typed)),
                StringComparer.Ordinal)
            : ImmutableDictionary<string, NormalizationSide>.Empty;

    private static IReadOnlyList<RuleCall> ReadRules(ProfileNode side, string phase, bool typed) =>
        side.TryGetOfKind(phase, JsonValueKind.Array, "a list of rules", "no rules", out var rules)
            ? [.. rules.Items().Select(rule => ReadRule(rule, typed))]
            : [];

    // A null argument is dropped. It is not stored as an empty string.
    private static RuleCall ReadRule(ProfileNode rule, bool typed)
    {
        var arguments = rule.Members().Where(property => property.Name is not ("rule" or "when")).ToArray();
        foreach (var dropped in arguments.Where(property => property.Value.Kind is JsonValueKind.Null))
            dropped.Value.Unusable("text, a number, true, false, a list or an object", "not written, so the argument is dropped");
        return new RuleCall(
            rule.Get("rule").Text(),
            rule.TryGet("when", out var when) ? ReadWhen(when, typed) : null,
            arguments.Where(property => property.Value.Kind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
                .ToImmutableDictionary(property => property.Name, property => Scalar(property.Value.Element), StringComparer.Ordinal),
            arguments.Where(property => property.Value.Kind is JsonValueKind.Array)
                .ToImmutableDictionary(property => property.Name, property => (IReadOnlyList<string>)[.. property.Value.Items().Select(item => item.Text())], StringComparer.Ordinal),
            arguments.Where(property => property.Value.Kind is JsonValueKind.Object)
                .ToImmutableDictionary(
                    property => property.Name,
                    property => (IReadOnlyDictionary<string, string>)property.Value.Members().ToImmutableDictionary(item => item.Name, item => item.Value.Text(), StringComparer.Ordinal),
                    StringComparer.Ordinal));
    }

    // A number keeps its JSON spelling, so 1.10 stays 1.10. False becomes the ordinal string "false".
    private static string Scalar(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? "",
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => "",
    };

    // Format version 2 reads a JSON number as an operand that is a number. Every other format version asks for text, as it
    // always has, and a number throws.
    private static WhenClause ReadWhen(ProfileNode when, bool typed)
    {
        var field = when.Get("field").Text();
        var equals = when.TryGet("equals", out var equalsNode) ? Operand(equalsNode, typed, false) : default;
        var notEquals = when.TryGet("notEquals", out var notEqualsNode) ? Operand(notEqualsNode, typed, false) : default;
        var items = when.TryGet("in", out var inn) ? inn.Items().Select(item => Operand(item, typed, true)).ToArray() : null;
        return new WhenClause(field, equals.Text, notEquals.Text, items is null ? null : [.. items.Select(item => item.Text!)])
        {
            Numbers = typed && (equals.Number is not null || notEquals.Number is not null || items is not null && items.Any(item => item.Number is not null))
                ? new WhenNumbers(equals.Number, notEquals.Number, items is null ? null : [.. items.Select(item => item.Number)])
                : null,
        };
    }

    private static (string? Text, decimal? Number) Operand(ProfileNode node, bool typed, bool required) =>
        typed && node.Kind is JsonValueKind.Number
            ? NumberOperand(node)
            : (required ? node.Text() : node.TextOrNull(), null);

    // The text of a number operand is its invariant decimal text with no trailing zeros, so 100 and 100.00 are one operand.
    private static (string? Text, decimal? Number) NumberOperand(ProfileNode node) =>
        node.Element.TryGetDecimal(out var number) && OperandNumbers.HoldsExactly(node.Element.GetRawText(), number)
            ? (OperandNumbers.Text(number), OperandNumbers.Normalized(number))
            : throw new ProfileCompileException([new ProfileError("OperandNotDecimal", $"{node.Path}: {node.Element.GetRawText()} is a number that the decimal type cannot hold exactly. Write a number the decimal type can hold exactly.")]);

    private static IReadOnlyList<PathDeclaration> ReadPaths(ProfileNode root) =>
        [.. root.Get("paths").Items().Select(path => ReadPath(path, root.Get("formatVersion").Element.GetInt32() is 2))];

    private static PathDeclaration ReadPath(ProfileNode path, bool versionTwo) => new(
        path.Get("id").Text(),
        ReadRoute(path.Get("route"), versionTwo),
        path.TryGet("passes", out var passes) ? [.. passes.Items().Select(pass => ReadPass(pass, versionTwo))] : [],
        path.TryGet("diff", out var diff) ? ReadDiff(diff, versionTwo) : null);

    // Format version 2 reads a JSON number as the operand. Every other format version reads text only, and a number there is
    // reported and left out, as it always was.
    private static RouteDeclaration ReadRoute(ProfileNode route, bool typed)
    {
        var rule = route.Get("rule").Text();
        var field = Optional(route, "field");
        var number = typed && route.TryGet("equals", out var operand) && operand.Kind is JsonValueKind.Number ? NumberOperand(operand) : default;
        return new RouteDeclaration(rule, field, number.Number is null ? Optional(route, "equals") : number.Text) { EqualsNumber = number.Number };
    }

    // The conserveTolerance member is read only in a profile of format version 2. In version 1 it is an unknown member, reported and ignored.
    private static PassDeclaration ReadPass(ProfileNode pass, bool tolerant) => new(
        pass.Get("id").Text(),
        pass.Get("pass").Text(),
        Strings(pass, "key"),
        Strings(pass, "block"),
        Strings(pass, "conserve"),
        Optional(pass, "many"),
        pass.TryGet("maxGroupSize", out var size) ? size.Element.GetInt32() : null)
    {
        ConserveTolerance = tolerant ? ReadConserveTolerance(pass) : null,
    };

    // A number written as text is read strictly invariant, as a tolerance bound is. Any other value is ConserveToleranceNotNumber.
    private static IReadOnlyDictionary<string, decimal>? ReadConserveTolerance(ProfileNode pass) =>
        pass.TryGetOfKind("conserveTolerance", JsonValueKind.Object, "an object", "not written", out var table)
            ? table.Members()
                .Select(member => (member.Name, Value: ConserveToleranceValue(member.Name, member.Value)))
                .ToImmutableDictionary(member => member.Name, member => member.Value, StringComparer.Ordinal)
            : null;

    private static decimal ConserveToleranceValue(string field, ProfileNode value) => value.Kind switch
    {
        JsonValueKind.Number => value.Element.GetDecimal(),
        JsonValueKind.String when decimal.TryParse(value.Element.GetString(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed) => parsed,
        _ => throw new ProfileCompileException([new ProfileError("ConserveToleranceNotNumber", $"conserveTolerance.{field} is not a number such as 0.01, or text such as \"0.01\".")]),
    };

    private static DiffDeclaration ReadDiff(ProfileNode diff, bool versionTwo) => new(
        diff.TryGet("fields", out var fields)
            ? fields.Members().ToImmutableDictionary(property => property.Name, property => ReadFieldDiff(property.Value, versionTwo), StringComparer.Ordinal)
            : ImmutableDictionary<string, FieldDiffDeclaration>.Empty);

    // The combine member is read only in a profile of format version 2. In version 1 it is an unknown member, reported and ignored.
    private static FieldDiffDeclaration ReadFieldDiff(ProfileNode field, bool versionTwo) => new(
        field.TryGet("tolerance", out var tolerance) ? ReadTolerance(tolerance, versionTwo) : new ToleranceDeclaration("Exact", null, null, null, null),
        Optional(field, "attributed"),
        field.TryGet("applicableWhen", out var when) ? ReadWhen(when, versionTwo) : null)
    {
        Combine = versionTwo ? Optional(field, "combine") : null,
    };

    // Kind is the first hit among both bounds, absolute, relative, attributed, then days.
    // A days value beside an absolute bound stays stored and does not set the kind.
    private static ToleranceDeclaration ReadTolerance(ProfileNode tolerance, bool typed)
    {
        var absolute = DecimalOrNull(tolerance, "absolute");
        var relative = DecimalOrNull(tolerance, "relative");
        var attributed = Optional(tolerance, "attributed");
        var days = IntOrNull(tolerance, "days", "not written");
        var kind = (absolute, relative, attributed, days) switch
        {
            (not null, not null, _, _) => "AbsoluteOrRelative",
            (not null, _, _, _) => "Absolute",
            (_, not null, _, _) => "Relative",
            (_, _, not null, _) => "Attributed",
            (_, _, _, not null) => "Days",
            _ => "Exact",
        };
        string[] unused = kind switch
        {
            "AbsoluteOrRelative" or "Absolute" or "Relative" => (attributed, days) switch
            {
                (not null, not null) => ["attributed", "days"],
                (not null, null) => ["attributed"],
                (null, not null) => ["days"],
                _ => [],
            },
            "Attributed" when days is not null => ["days"],
            _ => [],
        };
        foreach (var name in unused)
            tolerance.Get(name).Note(ProfileDiagnosticCodes.ShadowedMember, $"has no effect: this tolerance is read as {kind}, which does not use it.");
        return new ToleranceDeclaration(kind, absolute, relative, attributed, tolerance.TryGet("when", out var when) ? ReadWhen(when, typed) : null, days);
    }

    // A value of another kind is treated as absent, so the kind falls through to whatever remains.
    private static decimal? DecimalOrNull(ProfileNode element, string name) =>
        element.TryGet(name, out var value)
            ? value.Kind switch
            {
                JsonValueKind.String => StrictDecimal(name, value.Element.GetString()!),
                JsonValueKind.Number => value.Element.GetDecimal(),
                _ => NotUsable<decimal>(value, "a number, or text such as \"0.05\""),
            }
            : null;

    private static T? NotUsable<T>(ProfileNode value, string expected) where T : struct
    {
        value.Unusable(expected, "not written");
        return null;
    }

    // Profile JSON is RecDiffy's own format, so a number written as text is read strictly invariant: a sign and a
    // decimal point, nothing else. "0,05" is rejected, not read as 5 (#168, spec v3 §3.5 rule 6).
    private static decimal StrictDecimal(string name, string text) =>
        decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : throw new ProfileCompileException([new ProfileError("InvalidParameter", $"{name} \"{text}\" is not an invariant number such as \"0.05\".")]);

    // A source with no rowKey stores an empty string, and the run then uses the row ordinal.
    private static IReadOnlyDictionary<string, string> ReadSourceKeys(ProfileNode root) =>
        root.TryGetOfKind("sources", JsonValueKind.Object, "an object", "not written", out var sources)
            ? Sides(sources).ToDictionary(
                property => property.Name,
                property => property.Value.TryGet("rowKey", out var key) ? key.Text() : "",
                StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal);

    private static SearchLimits ReadLimits(ProfileNode root) =>
        root.TryGet("limits", out var limits)
            ? new SearchLimits(
                IntOr(limits, "maxGroupSize", SearchLimits.Default.MaxGroupSize),
                IntOr(limits, "maxBlockItems", SearchLimits.Default.MaxBlockItems),
                IntOr(limits, "maxTargetsPerComponent", SearchLimits.Default.MaxTargetsPerComponent),
                IntOr(limits, "maxNodesPerTarget", SearchLimits.Default.MaxNodesPerTarget))
            : SearchLimits.Default;

    private static int IntOr(ProfileNode element, string name, int fallback) =>
        IntOrNull(element, name, "its default") ?? fallback;

    // TryGetInt32 throws for a value that is not a number. A number that is not a whole number, or is too large, is not an int.
    private static int? IntOrNull(ProfileNode element, string name, string used) =>
        element.TryGet(name, out var value) switch
        {
            false => null,
            true when value.Element.TryGetInt32(out var parsed) => parsed,
            true => NotWhole(value, used),
        };

    private static int? NotWhole(ProfileNode value, string used)
    {
        value.Unusable("a whole number that fits in 32 bits", used);
        return null;
    }

    private static IReadOnlyList<string> Strings(ProfileNode element, string name) =>
        element.TryGetOfKind(name, JsonValueKind.Array, "a list of text", "an empty list", out var value)
            ? [.. value.Items().Select(item => item.Text())]
            : [];

    private static IReadOnlyDictionary<string, ConsolidationSide> ReadConsolidation(ProfileNode root) =>
        root.TryGetOfKind("consolidation", JsonValueKind.Object, "an object", "not written", out var node)
            ? Sides(node).ToImmutableDictionary(property => property.Name, property => ReadConsolidationSide(property.Value), StringComparer.Ordinal)
            : ImmutableDictionary<string, ConsolidationSide>.Empty;

    // corrTarget wins when both names are present. The default, when neither is present, is CANC.
    private static ConsolidationSide ReadConsolidationSide(ProfileNode side) => new(
        side.TryGet("lifecycle", out var lifecycle) ? ReadLifecycle(lifecycle) : null,
        side.TryGetOfKind("packages", JsonValueKind.Array, "a list of packages", "no packages", out var packages)
            ? [.. packages.Items().Select(ReadPackage)]
            : []);

    private static LifecyclePlan ReadLifecycle(ProfileNode lifecycle)
    {
        var corrTarget = Optional(lifecycle, "corrTarget");
        var corrPointsAt = Optional(lifecycle, "corrPointsAt");
        if (corrTarget is not null && lifecycle.TryGet("corrPointsAt", out var shadowed))
            shadowed.Note(ProfileDiagnosticCodes.ShadowedMember, "has no effect: corrTarget beside it takes precedence.");
        return new LifecyclePlan(
            Optional(lifecycle, "action") ?? "EventAction",
            Optional(lifecycle, "target") ?? "EventTarget",
            Optional(lifecycle, "scope") ?? "Counterparty",
            corrTarget ?? corrPointsAt ?? "CANC");
    }

    private static PackagePlan ReadPackage(ProfileNode package)
    {
        var aggregate = package.TryGetOfKind("aggregate", JsonValueKind.Object, "an object", "no aggregators", out var fields)
            ? fields.Members().Select(property => ReadAggregate(property.Name, property.Value.Text())).ToArray()
            : [];
        return new PackagePlan(
            Optional(package, "link") ?? "Parent_Link_ID",
            Optional(package, "role") ?? "Leg_Structure",
            Strings(package, "requiredRoles"),
            aggregate);
    }

    private static FieldAggregate ReadAggregate(string field, string text) => text switch
    {
        "Same" => new FieldAggregate(field, AggregateKind.Same, null, null),
        "Sum" => new FieldAggregate(field, AggregateKind.Sum, null, null),
        _ when text.StartsWith("FromRole(", StringComparison.Ordinal) && text.EndsWith(')') =>
            new FieldAggregate(field, AggregateKind.FromRole, text[9..^1], null),
        _ when text.StartsWith("DifferenceByRole(", StringComparison.Ordinal) && text.EndsWith(')') => Difference(field, text[17..^1]),
        _ => throw new ProfileCompileException([new ProfileError("InvalidParameter", $"Unknown aggregator '{text}'.")]),
    };

    // The split is not trimmed. A space after the comma is part of the second role.
    private static FieldAggregate Difference(string field, string roles)
    {
        var parts = roles.Split(',');
        return new FieldAggregate(field, AggregateKind.DifferenceByRole, parts[0], parts.Length > 1 ? parts[1] : null);
    }

    // Only a JSON string counts. A number in that slot is absent.
    private static string? Optional(ProfileNode element, string name) =>
        element.TryGet(name, out var value) switch
        {
            false => null,
            true when value.Kind is JsonValueKind.String => value.Element.GetString(),
            true => NotText(value),
        };

    private static string? NotText(ProfileNode value)
    {
        value.Unusable("text", "not written");
        return null;
    }
}
