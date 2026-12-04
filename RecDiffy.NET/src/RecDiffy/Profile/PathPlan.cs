using System.Text.Json.Serialization;
using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>One path: which rows it takes, how it matches them, and which fields it compares.</summary>
/// <param name="Id">The path's id.</param>
/// <param name="Route">Which rows the path takes.</param>
/// <param name="Passes">The matching passes in the order they run.</param>
/// <param name="Compared">The fields the path compares, in the order the profile declares the fields.</param>
public sealed record PathPlan(string Id, RouteDeclaration Route, IReadOnlyList<PassPlan> Passes, IReadOnlyList<ComparedFieldPlan> Compared)
{
    /// <summary>Format version 2: what the route reads on each row, decided at compile. Null when the route takes every row, and in format version 1.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ReadPlan? RouteRead { get; init; }
}
