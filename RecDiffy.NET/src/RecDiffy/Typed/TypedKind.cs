using System.Collections.Immutable;
using System.Globalization;
using System.Linq.Expressions;
using RecDiffy.Results;

namespace RecDiffy;

internal enum TypedKind
{
    Decimal,
    Date,
    Text,
}
