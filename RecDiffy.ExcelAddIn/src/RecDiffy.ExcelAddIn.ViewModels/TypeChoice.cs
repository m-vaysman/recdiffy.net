namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record TypeChoice(FieldType Type, string Label)
{
    public static IReadOnlyList<TypeChoice> All { get; } =
    [
        new(FieldType.Text, "Text"),
        new(FieldType.Identifier, "Identifier"),
        new(FieldType.Symbol, "Code"),
        new(FieldType.Decimal, "Number"),
        new(FieldType.Date, "Date"),
    ];
}
