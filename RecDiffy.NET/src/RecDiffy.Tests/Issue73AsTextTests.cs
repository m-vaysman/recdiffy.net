namespace RecDiffy.Tests;

// Issue 73, marking an argument as read as text. A name that is not among the arguments the declaration reads would change nothing
// and raise nothing, so the refusal of a Decimal or Date field for that argument would be silently off. It throws, as Reading does.
public class Issue73AsTextTests
{
    [Fact]
    public void An_argument_that_is_read_can_be_marked_as_read_as_text()
    {
        var declaration = RuleDeclaration.Scalars("from", "to").Column("from").AsText("from");

        Assert.True(Assert.Single(declaration.Sources).ReadAsText);
    }

    [Fact]
    public void A_misspelt_argument_is_refused()
    {
        var declaration = RuleDeclaration.Scalars("from", "to").Column("from");

        var thrown = Assert.Throws<ArgumentException>(() => declaration.AsText("frm"));

        Assert.Contains("'frm'", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_argument_marked_before_it_is_declared_as_read_is_refused()
    {
        var declaration = RuleDeclaration.Scalars("from", "to");

        Assert.Throws<ArgumentException>(() => declaration.AsText("from"));
    }

    [Fact]
    public void One_unknown_name_among_several_refuses_the_call()
    {
        var declaration = RuleDeclaration.Scalars("code", "quantity").Column("code");

        var thrown = Assert.Throws<ArgumentException>(() => declaration.AsText("code", "quantity"));

        Assert.Contains("'quantity'", thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void No_names_leave_the_declaration_as_it_was()
    {
        var declaration = RuleDeclaration.Scalars("from", "to").Column("from");

        var same = declaration.AsText();

        Assert.False(Assert.Single(same.Sources).ReadAsText);
    }
}
