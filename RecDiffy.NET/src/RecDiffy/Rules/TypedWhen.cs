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

// One operand of a condition or route as the compiler fixed it. A number operand holds its value. A text operand holds its
// text, and, when the subject is a Date field and the text is an ISO date, that date. Nothing is parsed again for a row.
internal readonly record struct TypedOperand(string Text, decimal? Number, DateOnly? Date);

// A condition of a profile of format version 2, with what it reads decided at compile: the declared field, or the source
// column. A field is compared as its typed value and a column as its trimmed text. Source is a field when the profile
// declares one by the name, so a field that holds nothing is unknown, whatever a column of the same name holds.
internal sealed record TypedWhen(string Field, ReadSource Source, WhenOperator Operator, ImmutableArray<TypedOperand> Operands)
{
    // A clause whose author names a blank is testing for one, so a blank the source states answers it.
    public bool NamesBlank { get; } = Operands.Any(operand => operand.Number is null && string.IsNullOrWhiteSpace(operand.Text));

    // A route that names the empty text takes a row whose field holds nothing.
    public bool NamesEmpty { get; } = Operands.Any(operand => operand.Number is null && operand.Text.Length == 0);

    public static TypedWhen Of(WhenClause clause, ResolvedRead subject)
    {
        ArgumentNullException.ThrowIfNull(clause);
        ArgumentNullException.ThrowIfNull(subject);
        return new TypedWhen(clause.Field, subject.Source, OperatorOf(clause), OperandsOf(clause, subject));
    }

    public static TypedWhen OfRoute(RouteDeclaration route, ResolvedRead subject)
    {
        ArgumentNullException.ThrowIfNull(route);
        ArgumentNullException.ThrowIfNull(subject);
        return new TypedWhen(subject.Name, subject.Source, WhenOperator.Is, [Operand(route.EqualsValue ?? "", route.EqualsNumber, subject)]);
    }

    // For a plan built without the compiled read contract: the declared field when there is one, and otherwise the column.
    public static TypedWhen FromSchema(WhenClause clause, IReadOnlyList<FieldDeclaration> fields)
    {
        ArgumentNullException.ThrowIfNull(clause);
        ArgumentNullException.ThrowIfNull(fields);
        return Of(
            clause,
            fields.FirstOrDefault(field => string.Equals(field.Name, clause.Field, StringComparison.Ordinal)) is { } declared
                ? new ResolvedRead(ReadSource.Field, declared.Name, declared)
                : new ResolvedRead(ReadSource.Column, clause.Field, null));
    }

    private static WhenOperator OperatorOf(WhenClause clause) => clause switch
    {
        { EqualsValue: not null } => WhenOperator.Is,
        { NotEquals: not null } => WhenOperator.IsNot,
        { In: not null } => WhenOperator.IsOneOf,
        _ => WhenOperator.None,
    };

    private static ImmutableArray<TypedOperand> OperandsOf(WhenClause clause, ResolvedRead subject) => clause switch
    {
        { EqualsValue: { } text } => [Operand(text, clause.Numbers?.EqualsValue, subject)],
        { NotEquals: { } text } => [Operand(text, clause.Numbers?.NotEquals, subject)],
        { In: { } values } => [.. values.Select((text, index) => Operand(text, NumberAt(clause.Numbers?.In, index), subject))],
        _ => [],
    };

    public static decimal? NumberAt(IReadOnlyList<decimal?>? numbers, int index) =>
        numbers is not null && index < numbers.Count ? numbers[index] : null;

    private static TypedOperand Operand(string text, decimal? number, ResolvedRead subject) =>
        new(text, number, number is null && subject.Field is { Type: FieldType.Date } ? IsoDate(text) : null);

    // The date a Date field's operand names: yyyy-MM-dd and nothing else.
    public static DateOnly? IsoDate(string text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}
