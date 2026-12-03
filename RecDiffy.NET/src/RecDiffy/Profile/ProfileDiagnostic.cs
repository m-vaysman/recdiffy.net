using System.Collections.Immutable;

namespace RecDiffy;

/// <summary>
/// Something in the profile text that the reader accepted but did not use, or used differently from what was written.
/// A diagnostic is information only: the profile compiles, and hashes, exactly as it did before the reader reported it.
/// </summary>
/// <param name="Code">One of <see cref="ProfileDiagnosticCodes"/>.</param>
/// <param name="Path">Where in the profile text, for example <c>paths[0].diff.fields.Price.tolerence</c>.</param>
/// <param name="Message">What the reader did with it.</param>
public sealed record ProfileDiagnostic(string Code, string Path, string Message);

/// <summary>The stable codes of <see cref="ProfileDiagnostic"/>.</summary>
public static class ProfileDiagnosticCodes
{
    /// <summary>A member the reader never asks for at that position, such as a misspelt name.</summary>
    public const string UnknownMember = "UnknownMember";

    /// <summary>A member of a normalization side that is not one of the four phases.</summary>
    public const string UnknownPhase = "UnknownPhase";

    /// <summary>A side name under sources, normalization or consolidation that is not <c>left</c> or <c>right</c>. The run never reads it.</summary>
    public const string UnknownSide = "UnknownSide";

    /// <summary>The same member name twice in one object. The reader takes the last.</summary>
    public const string RepeatedMember = "RepeatedMember";

    /// <summary>A member of a JSON type the reader cannot use, read as absent or as its default.</summary>
    public const string WrongType = "WrongType";

    /// <summary>A JSON null the reader read as empty text, as absent, or as a dropped argument.</summary>
    public const string NullValue = "NullValue";

    /// <summary>Enum text that is not an exact member name, such as a number or a comma list, which the reader still accepts.</summary>
    public const string LenientEnum = "LenientEnum";

    /// <summary>A member that is present but has no effect, because another member beside it takes precedence.</summary>
    public const string ShadowedMember = "ShadowedMember";

    /// <summary>A member that is read and then has no effect at its position, such as <c>maxGroupSize</c> on a <c>match.sharedRef</c> pass, which always uses the profile's limit.</summary>
    public const string UnusedMember = "UnusedMember";

    /// <summary>A <c>diff.fields</c> entry for a declared field the engine does not compare, because its role is neither Key nor Economic.</summary>
    public const string UncomparedField = "UncomparedField";
}
