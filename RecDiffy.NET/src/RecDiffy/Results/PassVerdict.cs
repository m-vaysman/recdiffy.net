using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public enum PassVerdict
{
    Committed,
    NoKey,
    NoCandidate,
    Vetoed,
    Contest,
    SearchIncomplete,
}
