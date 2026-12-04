using System.Collections.Immutable;
using System.Globalization;

namespace RecDiffy.Rules;

public enum RulePhase
{
    Identify = 1,
    Parse = 2,
    Derive = 3,
    Validate = 4,
}
