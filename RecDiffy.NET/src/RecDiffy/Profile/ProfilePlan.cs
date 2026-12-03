using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>
/// What a compiled profile will run, read from the compiled model and not from the profile text. A profile with the same
/// plan runs the same, whatever else its text says.
/// </summary>
/// <param name="Left">The left side's plan.</param>
/// <param name="Right">The right side's plan.</param>
/// <param name="Paths">The paths in the order a row is offered to them: a row goes to the first path whose route takes it.</param>
/// <param name="Midpoint">How the profile rounds a midpoint.</param>
/// <param name="Limits">The search limits, with the defaults filled in.</param>
public sealed record ProfilePlan(SidePlan Left, SidePlan Right, IReadOnlyList<PathPlan> Paths, MidpointMode Midpoint, SearchLimits Limits)
{
    /// <summary>The plan of one side.</summary>
    /// <param name="side">The side.</param>
    /// <returns>The side's plan.</returns>
    public SidePlan For(Side side) => side == Side.Left ? Left : Right;
}

/// <summary>What one side's rows go through before they are matched.</summary>
/// <param name="Name">The side's name in the profile: <c>left</c> or <c>right</c>.</param>
/// <param name="RowKey">The source column that identifies a row. Empty when the profile declares none, and a row is then identified by its position.</param>
/// <param name="DeclaredColumns">The source columns the profile declares this side reads, or null when it declares none and the names are not checked. An empty list is a declaration of no columns.</param>
/// <param name="Rules">The side's rules in the order they run: identify, then parse, then derive, then validate, each in profile order.</param>
/// <param name="Lifecycle">How the side collapses a lifecycle of events, or null when it has none.</param>
/// <param name="Packages">How the side merges the legs of a package, in profile order. Empty when it has none.</param>
public sealed record SidePlan(
    string Name,
    string RowKey,
    IReadOnlyList<string>? DeclaredColumns,
    IReadOnlyList<RulePlan> Rules,
    ConsolidationLifecycle? Lifecycle,
    IReadOnlyList<ConsolidationPackage> Packages);

/// <summary>One rule of a side, as compiled.</summary>
/// <param name="RuleId">The rule's id, such as <c>decimal.parse</c>.</param>
/// <param name="Phase">The phase the rule belongs to.</param>
/// <param name="Condition">The rule's <c>when</c>, or null when it runs on every row. The condition's field is read from a declared field that an earlier rule wrote, and otherwise from the source column of that name.</param>
/// <param name="Writes">The declared fields the rule writes, as the rule declares them.</param>
/// <param name="ReadsFields">The declared fields the rule reads, as the rule declares them.</param>
/// <param name="ReadsColumns">The source columns the rule reads: the column named by its <c>from</c>, and the other columns the engine knows that rule id reads. Unknown for a rule that is not one the engine ships, because the engine cannot know which columns such a rule reads.</param>
/// <param name="Call">The rule's parameters as the profile wrote them, such as the formats of a date.</param>
public sealed record RulePlan(
    string RuleId,
    RulePhase Phase,
    WhenClause? Condition,
    IReadOnlyList<string> Writes,
    IReadOnlyList<string> ReadsFields,
    KnownNames ReadsColumns,
    RuleCall Call);

/// <summary>A list of names that is either known or explicitly unknown. An unknown list is not an empty one.</summary>
/// <param name="IsKnown">False when the engine cannot know the names.</param>
/// <param name="Names">The names, in the order the rule gives them. Empty when unknown.</param>
public sealed record KnownNames(bool IsKnown, IReadOnlyList<string> Names)
{
    /// <summary>The names are not known.</summary>
    public static KnownNames Unknown { get; } = new(false, []);

    /// <summary>The names are exactly these.</summary>
    /// <param name="names">The names.</param>
    /// <returns>The known names.</returns>
    public static KnownNames Of(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return new KnownNames(true, [.. names]);
    }
}

/// <summary>One path: which rows it takes, how it matches them, and which fields it compares.</summary>
/// <param name="Id">The path's id.</param>
/// <param name="Route">Which rows the path takes.</param>
/// <param name="Passes">The matching passes in the order they run.</param>
/// <param name="Compared">The fields the path compares, in the order the profile declares the fields.</param>
public sealed record PathPlan(string Id, RouteDeclaration Route, IReadOnlyList<PassPlan> Passes, IReadOnlyList<ComparedFieldPlan> Compared);

/// <summary>One matching pass, with the defaults the engine applies filled in.</summary>
/// <param name="Id">The pass's id.</param>
/// <param name="Pass">The pass kind, such as <c>match.naturalKey</c>.</param>
/// <param name="Key">The key fields of a pair pass. A <c>match.sharedRef</c> pass with none declared has the engine's default key. Empty for a group pass.</param>
/// <param name="Block">The block fields of a group pass. Empty for a pair pass.</param>
/// <param name="Conserve">The fields a group pass sums and conserves. Empty for a pair pass.</param>
/// <param name="Many">The side that holds the many rows of a group pass, or null for a pair pass.</param>
/// <param name="BucketFields">The fields that decide which rows can meet: the key of a pair pass, the block of a group pass.</param>
/// <param name="MaxGroupSize">The largest group the pass searches. A <c>match.sharedRef</c> pass always uses the profile's limit.</param>
public sealed record PassPlan(
    string Id,
    string Pass,
    IReadOnlyList<string> Key,
    IReadOnlyList<string> Block,
    IReadOnlyList<string> Conserve,
    Side? Many,
    IReadOnlyList<string> BucketFields,
    int MaxGroupSize)
{
    /// <summary>Format version 2: for each conserved field that declares one, the absolute tolerance within which a group's sum still conserves the value on the one side. A field that is absent conserves exactly, and so does one that declares 0, so neither is listed.</summary>
    public IReadOnlyDictionary<string, decimal> ConserveTolerance { get; init; } = System.Collections.Immutable.ImmutableDictionary<string, decimal>.Empty;
}

/// <summary>A field a path compares. The engine compares every field whose role is Key or Economic.</summary>
/// <param name="Field">The declared field.</param>
/// <param name="Tolerance">The tolerance. A field the path does not declare is <c>Exact</c>.</param>
/// <param name="ApplicableWhen">The condition under which the field is compared, or null when it always is.</param>
/// <param name="Attribution">The name of the attribution that explains a difference, or null when there is none.</param>
public sealed record ComparedFieldPlan(FieldDeclaration Field, ToleranceDeclaration Tolerance, WhenClause? ApplicableWhen, string? Attribution)
{
    /// <summary>Format version 2: how the field's value is obtained when an entry combines rows, <c>sum</c> or <c>same</c>, or null when the profile declares nothing.</summary>
    public string? Combine { get; init; }
}
