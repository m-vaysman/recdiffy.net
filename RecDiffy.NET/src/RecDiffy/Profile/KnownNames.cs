using System.Text.Json.Serialization;
using RecDiffy.Rules;

namespace RecDiffy;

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
