using System.Collections.Immutable;
using System.Globalization;

namespace RecDiffy.Rules;

internal enum WhenOperator
{
    None,
    Is,
    IsNot,
    IsOneOf,
}
