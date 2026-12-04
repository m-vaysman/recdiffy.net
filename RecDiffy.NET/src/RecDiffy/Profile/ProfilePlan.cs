using System.Text.Json.Serialization;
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
