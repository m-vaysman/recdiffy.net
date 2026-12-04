using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public sealed record RunInfo(string ProfileHash, string ReferenceId, string ReferenceHash, string EngineVersion)
{
    /// <summary>How each side's text was read, keyed by side name (<c>left</c>, <c>right</c>).</summary>
    public IReadOnlyDictionary<string, SideReading> Reading { get; init; } = ImmutableDictionary<string, SideReading>.Empty;
}
