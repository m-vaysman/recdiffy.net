namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record QuoteChoice(char Character, string Label)
{
    public static IReadOnlyList<QuoteChoice> All { get; } =
    [
        new('"', "Double quote (\")"),
        new('\'', "Single quote (')"),
    ];

    public static QuoteChoice For(char character) =>
        All.FirstOrDefault(choice => choice.Character == character) ?? new(character, $"'{character}'");
}
