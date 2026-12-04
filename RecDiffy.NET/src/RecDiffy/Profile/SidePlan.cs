using System.Text.Json.Serialization;
using RecDiffy.Rules;

namespace RecDiffy;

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
