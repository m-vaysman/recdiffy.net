using System.Collections.Immutable;

namespace RecDiffy;

/// <summary>How a rule call can write one argument: as text or a number, as a list, or as an object.</summary>
internal enum ArgumentKind
{
    Scalar,
    List,
    Map,
}
