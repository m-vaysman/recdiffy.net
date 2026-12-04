using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

internal enum AggregateKind
{
    Same,
    Sum,
    FromRole,
    DifferenceByRole,
}
