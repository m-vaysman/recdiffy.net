using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

// Compared is keyed by the name of the field, for each field the path's diff declares.
internal sealed record PathReads(ResolvedRead? Route, ImmutableDictionary<string, ComparedReads> Compared)
{
    public TypedWhen? RouteTyped { get; init; }
}
