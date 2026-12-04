using System.Collections.Immutable;
using System.Globalization;
using System.Linq.Expressions;
using RecDiffy.Results;

namespace RecDiffy;

// One selected member pair: the field it becomes, the column each side reads, how to read it, and its kind.
internal sealed record TypedPair(string Field, string LeftColumn, string RightColumn, Func<object, object?> ReadLeft, Func<object, object?> ReadRight, TypedKind Kind, bool Key, decimal? Tolerance, TypedMeaning? Meaning = null)
{
    public static TypedPair Of<TLeft, TLeftValue, TRight, TRightValue>(Expression<Func<TLeft, TLeftValue>> left, Expression<Func<TRight, TRightValue>> right, bool key)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        var leftKind = Typed.KindOf(typeof(TLeftValue), nameof(left));
        var rightKind = Typed.KindOf(typeof(TRightValue), nameof(right));
        if (leftKind != rightKind)
            throw new ArgumentException($"'{Typed.MemberPath(left)}' is a {leftKind} and '{Typed.MemberPath(right)}' is a {rightKind}; a pair must be the same kind.", nameof(right));
        var readLeft = left.Compile();
        var readRight = right.Compile();
        return new TypedPair(
            Typed.MemberPath(left),
            Typed.MemberPath(left),
            Typed.MemberPath(right),
            row => readLeft((TLeft)row),
            row => readRight((TRight)row),
            leftKind,
            key,
            null);
    }
}
