using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record AttributionRead(AttributionInputRole Role, ResolvedRead Read);
