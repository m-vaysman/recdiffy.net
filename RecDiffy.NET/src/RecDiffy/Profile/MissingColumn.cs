using System.Globalization;

namespace RecDiffy;

/// <summary>A column a profile reads that a file does not have.</summary>
public sealed record MissingColumn(Side Side, string Column, string Location, string? Suggestion)
{
    public string Message => Suggestion is null
        ? $"'{Column}' not found in {Name}."
        : $"'{Column}' not found in {Name}; did you mean '{Suggestion}'?";

    private string Name => Side is Side.Left ? "left" : "right";
}
