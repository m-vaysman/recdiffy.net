using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace RecDiffy;

/// <summary>The document a builder produced, or the problems that stopped it. Exactly one of the two is present.</summary>
public sealed record ProfileBuildResult(ProfileDocument? Document, IReadOnlyList<ProfileProblem> Problems)
{
    [MemberNotNullWhen(true, nameof(Document))]
    public bool Succeeded => Document is not null;
}
