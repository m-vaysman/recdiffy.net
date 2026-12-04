using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public enum InputValidity
{
    Valid,
    ValidWithWarnings,
    Invalid,
}
