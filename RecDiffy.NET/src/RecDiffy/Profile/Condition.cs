using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace RecDiffy;

/// <summary>Conditions for a rule's <c>when</c>, a tolerance's <c>when</c>, or a field's <c>applicableWhen</c>.</summary>
public static class Condition
{
    public static WhenClause Equal(string field, string value)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(value);
        return new WhenClause(field, value, null, null);
    }

    public static WhenClause NotEqual(string field, string value)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(value);
        return new WhenClause(field, null, value, null);
    }

    public static WhenClause In(string field, params string[] values)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(values);
        return new WhenClause(field, null, null, [.. values]);
    }

    internal static WhenClause? Frozen(WhenClause? when) => when is { In: { } values } ? when with { In = [.. values] } : when;
}
