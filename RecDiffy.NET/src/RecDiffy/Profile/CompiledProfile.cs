using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

public sealed class CompiledProfile
{
    private readonly Lazy<ProfilePlan> _plan;

    internal CompiledProfile(
        string profileId,
        string version,
        int formatVersion,
        string hash,
        ProfileDocument document,
        IReadOnlyList<CompiledRule> leftRules,
        IReadOnlyList<CompiledRule> rightRules)
    {
        ArgumentNullException.ThrowIfNull(profileId);
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(hash);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(leftRules);
        ArgumentNullException.ThrowIfNull(rightRules);
        ProfileId = profileId;
        Version = version;
        FormatVersion = formatVersion;
        Hash = hash;
        Document = document;
        LeftRules = leftRules;
        RightRules = rightRules;
        _plan = new Lazy<ProfilePlan>(() => ProfilePlanBuilder.From(this));
    }

    public string ProfileId { get; }

    public string Version { get; }

    public int FormatVersion { get; }

    public string Hash { get; }

    public ProfileDocument Document { get; }

    /// <summary>What the reader ignored when it read the profile text: <see cref="ProfileDocument.Diagnostics"/> of <see cref="Document"/>.</summary>
    public IReadOnlyList<ProfileDiagnostic> Diagnostics => Document.Diagnostics;

    /// <summary>How each side's text is read, resolved once at compile and keyed by side name (<c>left</c>, <c>right</c>).</summary>
    public IReadOnlyDictionary<string, SideReading> Reading { get; internal init; } = ImmutableDictionary<string, SideReading>.Empty;

    internal AttributionRegistry Attributions { get; init; } = AttributionRegistry.Empty;

    // Format version 2: what every condition, rule argument and attribution reads, decided at compile. Null in format version 1.
    internal ReadContract? Reads { get; init; }

    /// <summary>What this profile will run, read from the compiled model: each side's rules, consolidation and declared columns, and each path's passes and compared fields.</summary>
    public ProfilePlan Plan => _plan.Value;

    internal IReadOnlyList<CompiledRule> LeftRules { get; }

    internal IReadOnlyList<CompiledRule> RightRules { get; }
}
