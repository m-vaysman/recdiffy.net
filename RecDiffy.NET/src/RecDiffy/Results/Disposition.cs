using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public enum Disposition
{
    Matched,
    Ambiguous,
    SearchIncomplete,
    LeftOnly,
    RightOnly,
    Quarantined,
    Suppressed,
}
