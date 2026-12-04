using System.Collections.Immutable;
using System.Globalization;
using System.Linq.Expressions;
using RecDiffy.Results;

namespace RecDiffy;

internal static class Typed
{
    // Nullable unwraps to the inner type. Nullability does not change the kind.
    public static TypedKind KindOf(Type type, string parameter) => (Nullable.GetUnderlyingType(type) ?? type) switch
    {
        var t when t == typeof(decimal) || t == typeof(int) || t == typeof(long) => TypedKind.Decimal,
        var t when t == typeof(DateOnly) || t == typeof(DateTime) => TypedKind.Date,
        var t when t == typeof(string) => TypedKind.Text,
        var t => throw new ArgumentException($"A {t.Name} member cannot be matched or compared. Use decimal, int, long, DateOnly, DateTime or string.", parameter),
    };

    // The member chain from the parameter, joined with dots: row => row.Ref is "Ref", row => row.Header.Ref is "Header.Ref".
    public static string MemberPath(LambdaExpression selector)
    {
        var members = new List<string>();
        var current = selector.Body;
        while (current is MemberExpression member)
        {
            members.Insert(0, member.Member.Name);
            current = member.Expression;
        }

        return current is ParameterExpression && members.Count > 0
            ? Delimited.Join('.', members)
            : throw new ArgumentException($"'{selector}' must select a property or field of its argument, such as row => row.Amount.", nameof(selector));
    }

    public static decimal? Decimal(object? value) => value switch
    {
        null => null,
        decimal number => number,
        int number => number,
        long number => number,
        _ => throw new InvalidCastException($"Expected a decimal, int or long, not {value.GetType().Name}."),
    };

    // A DateTime loses its time of day.
    public static DateOnly? Date(object? value) => value switch
    {
        null => null,
        DateOnly date => date,
        DateTime time => DateOnly.FromDateTime(time),
        _ => throw new InvalidCastException($"Expected a DateOnly or DateTime, not {value.GetType().Name}."),
    };
}
