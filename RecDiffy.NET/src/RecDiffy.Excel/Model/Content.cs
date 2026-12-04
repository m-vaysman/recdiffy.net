namespace RecDiffy.Excel.Model;

internal static class Content
{
    public static CellContent Of(object? value) => value switch
    {
        null => BlankContent.Instance,
        CellContent content => content,
        string { Length: 0 } => BlankContent.Instance,
        string text => new TextContent(text),
        decimal number => new NumberContent(number),
        int number => new NumberContent(number),
        long number => new NumberContent(number),
        DateOnly date => new DateContent(date),
        _ => new TextContent(value.ToString() ?? ""),
    };

    public static FormulaContent Formula(string formula) => new(formula.StartsWith('=') ? formula[1..] : formula);
}
