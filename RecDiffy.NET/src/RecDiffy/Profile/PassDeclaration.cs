using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace RecDiffy;

public sealed record PassDeclaration(
    string Id,
    string Pass,
    IReadOnlyList<string> Key,
    IReadOnlyList<string> Block,
    IReadOnlyList<string> Conserve,
    string? Many,
    int? MaxGroupSize)
{
    /// <summary>Format version 2 only: the absolute tolerance, per conserved field, within which a group's sum still conserves. Null when the profile declares none. A field that is absent, or 0, conserves exactly.</summary>
    public IReadOnlyDictionary<string, decimal>? ConserveTolerance { get; init; }
}
