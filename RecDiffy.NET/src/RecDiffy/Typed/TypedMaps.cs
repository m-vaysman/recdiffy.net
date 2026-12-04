using System.Collections.Immutable;

namespace RecDiffy;

// The two tables a profile holds for one member: what each side's spelling is read as.
internal sealed record TypedMaps(ImmutableDictionary<string, string> Left, ImmutableDictionary<string, string> Right);
