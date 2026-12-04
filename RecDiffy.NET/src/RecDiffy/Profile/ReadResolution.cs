using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record ReadResolution(ReadContract? Contract, ImmutableArray<ProfileError> Errors)
{
    public static ReadResolution None { get; } = new(null, []);
}
