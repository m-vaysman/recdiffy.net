using RecDiffy.Rules;

namespace RecDiffy.Tests;

// Issue 73, typed operands. An operand names a blank when it is the empty text, and in no other case: a whitespace-only operand
// is text like any other, so it does not ask whether a blank holds. A condition, a route and the evaluator that answers a blank
// use the one definition.
public class Issue73BlankOperandTests
{
    private static readonly ResolvedRead Kind = new(ReadSource.Field, "Kind", new FieldDeclaration("Kind", FieldType.Symbol, FieldRole.Identity, 0));

    private static readonly ResolvedRead Desk = new(ReadSource.Column, "Desk", null);

    private static TypedWhen On(ResolvedRead subject, string? equals = null, string? notEquals = null, string[]? any = null) =>
        TypedWhen.Of(new WhenClause(subject.Name, equals, notEquals, any), subject);

    private static RowContext StatedBlankKind() =>
        RowContext.Create("1", Side.Left, new Dictionary<string, object?>(StringComparer.Ordinal) { ["Kind"] = "", ["Desk"] = "   " })
            .Write("Kind", CanonicalCell.Null(FieldType.Symbol, EmptyReason.BlankInSource), "test", null, null);

    [Theory]
    [InlineData("", true)]
    [InlineData(" ", false)]
    [InlineData("  ", false)]
    [InlineData("\t", false)]
    [InlineData("Bond", false)]
    public void An_equals_operand_names_a_blank_only_when_it_is_the_empty_text(string operand, bool namesBlank)
    {
        Assert.Equal(namesBlank, On(Kind, equals: operand).NamesBlank);
        Assert.Equal(namesBlank, On(Kind, notEquals: operand).NamesBlank);
        Assert.Equal(namesBlank, On(Kind, any: ["x", operand]).NamesBlank);
    }

    [Fact]
    public void A_number_operand_names_no_blank()
    {
        var number = TypedWhen.Of(new WhenClause("Kind", "0", null, null) { Numbers = new WhenNumbers(0m, null, null) }, Kind);

        Assert.False(number.NamesBlank);
    }

    [Fact]
    public void A_blank_the_source_states_answers_the_empty_text_and_leaves_a_whitespace_operand_unknown()
    {
        var row = StatedBlankKind();

        Assert.Equal(Truth.Yes, TypedWhenTruth.Of(On(Kind, equals: ""), row));
        Assert.Equal(Truth.No, TypedWhenTruth.Of(On(Kind, notEquals: ""), row));
        Assert.Equal(Truth.Unknown, TypedWhenTruth.Of(On(Kind, equals: " "), row));
        Assert.Equal(Truth.Unknown, TypedWhenTruth.Of(On(Kind, notEquals: " "), row));
        Assert.Equal(Truth.Unknown, TypedWhenTruth.Of(On(Kind, equals: "Bond"), row));
    }

    [Fact]
    public void A_blank_column_answers_the_empty_text_and_leaves_a_whitespace_operand_unknown()
    {
        var row = StatedBlankKind();

        Assert.Equal(Truth.Yes, TypedWhenTruth.Of(On(Desk, equals: ""), row));
        Assert.Equal(Truth.Unknown, TypedWhenTruth.Of(On(Desk, equals: " "), row));
        Assert.Equal(Truth.Unknown, TypedWhenTruth.Of(On(Desk, equals: "   "), row));
    }

    [Fact]
    public void A_route_names_a_blank_by_the_same_definition()
    {
        var route = (string operand) => TypedWhen.OfRoute(new RouteDeclaration("route.byField", "Kind", operand), Kind);

        Assert.True(TypedWhenTruth.Routes(route(""), StatedBlankKind()));
        Assert.False(TypedWhenTruth.Routes(route(" "), StatedBlankKind()));
    }
}
