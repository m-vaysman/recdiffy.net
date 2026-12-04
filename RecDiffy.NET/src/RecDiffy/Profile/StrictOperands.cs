using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

// A condition or route operand of a profile of format version 2 says which comparison the author means by how it is written:
// a number is written without quotes and is compared as a number, and text is written in quotes and is compared as text. The
// two are not mixed. A Decimal field is compared with a number that its scale can hold, a Date field with an ISO date, and any
// other field, or a source column, with text. The empty text is the one operand every subject accepts: it names a blank.
// Each refusal names where in the profile the operand is.
internal static class StrictOperands
{
    private const string QuotedNumber = "QuotedNumberOperand";
    private const string NumberOnText = "NumberOperandOnTextSubject";
    private const string BeyondScale = "OperandBeyondScale";
    private const string NotDate = "OperandNotDate";
    private const string NeedsVersion2 = "NumberOperandNeedsVersion2";

    // The operands of a clause that the profile can get wrong, each with where it is written, its text and its number.
    private readonly record struct Operand(string Place, string Text, decimal? Number);

    public static IEnumerable<ProfileError> Errors(string where, ResolvedRead subject, WhenClause clause)
    {
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(clause);
        return OperandsOf(clause).Select(operand => Check($"{where}.{operand.Place}", subject, operand)).OfType<ProfileError>();
    }

    public static IEnumerable<ProfileError> RouteErrors(string where, ResolvedRead subject, RouteDeclaration route)
    {
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(route);
        return route.EqualsValue is { } text
            ? Check($"{where}.equals", subject, new Operand("equals", text, route.EqualsNumber)) is { } error ? [error] : []
            : [];
    }

    // A document built in code can carry a number operand whatever its format version. Only version 2 reads one, so any other version refuses it.
    public static IEnumerable<ProfileError> OutsideVersion2(ProfileDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var rules = document.Normalization.OrderBy(pair => pair.Key, StringComparer.Ordinal).SelectMany(pair =>
            ProfileValidation.Phases(pair.Value).SelectMany(phase => phase.Calls.Select((call, index) => ($"normalization.{pair.Key}.{phase.Phase}[{index.ToInvariant()}].when", call.When))));
        var diffs = document.Paths.SelectMany((path, index) => (path.Diff?.Fields ?? ImmutableDictionary<string, FieldDiffDeclaration>.Empty)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .SelectMany(pair => (IEnumerable<(string Where, WhenClause? When)>)
            [
                ($"paths[{index.ToInvariant()}].diff.fields.{pair.Key}.applicableWhen", pair.Value.ApplicableWhen),
                ($"paths[{index.ToInvariant()}].diff.fields.{pair.Key}.tolerance.when", pair.Value.Tolerance.When),
            ]));
        var clauses = rules.Concat(diffs)
            .Where(site => site.Item2?.Numbers is not null)
            .Select(site => Refusal(site.Item1, document));
        var routes = document.Paths
            .Select((path, index) => (Where: $"paths[{index.ToInvariant()}].route.equals", path.Route))
            .Where(site => site.Route.EqualsNumber is not null)
            .Select(site => Refusal(site.Where, document));
        return [.. clauses, .. routes];
    }

    private static ProfileError Refusal(string where, ProfileDocument document) =>
        new(NeedsVersion2, $"{where}: an operand is written as a number, which only format version 2 reads. This profile is format version {document.FormatVersion.ToInvariant()}. Write the operand as text.");

    private static IEnumerable<Operand> OperandsOf(WhenClause clause) => clause switch
    {
        { EqualsValue: { } text } => [new Operand("equals", text, clause.Numbers?.EqualsValue)],
        { NotEquals: { } text } => [new Operand("notEquals", text, clause.Numbers?.NotEquals)],
        { In: { } values } => values.Select((text, index) => new Operand($"in[{index.ToInvariant()}]", text, TypedWhen.NumberAt(clause.Numbers?.In, index))),
        _ => [],
    };

    private static ProfileError? Check(string place, ResolvedRead subject, Operand operand) => (operand.Number, subject.Field) switch
    {
        ({ } number, { Type: FieldType.Decimal, Scale: >= 0 and <= 28 and var scale }) when decimal.Round(number, scale) != number =>
            new ProfileError(BeyondScale, $"{place}: the operand {OperandNumbers.Text(number)} has {Places(number).ToInvariant()} decimal places, and '{subject.Name}' keeps {scale.ToInvariant()}, so no value of the field can equal it. Write at most {scale.ToInvariant()} decimal places."),
        ({ }, { Type: FieldType.Decimal }) => null,
        ({ } number, _) =>
            new ProfileError(NumberOnText, $"{place}: the operand {OperandNumbers.Text(number)} is a number, but {Describe(subject)}. {Advice(subject, number)}"),
        (null, { Type: FieldType.Decimal }) when operand.Text.Length > 0 =>
            new ProfileError(QuotedNumber, $"{place}: the operand \"{operand.Text}\" is text, but '{subject.Name}' is a Decimal field, which is compared with a number. Write 0, not \"0\"."),
        (null, { Type: FieldType.Date }) when operand.Text.Length > 0 && TypedWhen.IsoDate(operand.Text) is null =>
            new ProfileError(NotDate, $"{place}: the operand \"{operand.Text}\" is not an ISO date, and '{subject.Name}' is a Date field. Write the date as \"yyyy-MM-dd\", such as \"2026-01-05\"."),
        _ => null,
    };

    private static string Describe(ResolvedRead subject) => subject.Field switch
    {
        { Type: FieldType.Date } => $"'{subject.Name}' is a Date field, which is compared with a date",
        { Type: var type } => $"'{subject.Name}' is {Article(type)} field, which is compared as text",
        _ => $"'{subject.Name}' is a source column, which is compared as text",
    };

    private static string Advice(ResolvedRead subject, decimal number) => subject.Field switch
    {
        { Type: FieldType.Date } => "Write the date as text such as \"2026-01-05\".",
        _ => $"Write it in quotes: \"{OperandNumbers.Text(number)}\".",
    };

    private static string Article(FieldType type) => type is FieldType.Identifier ? "an Identifier" : $"a {type}";

    private static int Places(decimal number) => (decimal.GetBits(number)[3] >> 16) & 0xFF;
}
