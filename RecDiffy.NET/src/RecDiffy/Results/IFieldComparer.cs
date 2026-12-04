using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

internal interface IFieldComparer<T>
    where T : unmanaged
{
    FieldOutcome Compare(in T left, in T right, out Delta delta);
}
