using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy;

internal sealed record ReadingOutcome(ImmutableDictionary<string, ResolvedReading> Sides, IReadOnlyList<ProfileError> Errors);
