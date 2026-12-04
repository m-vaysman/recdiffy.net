namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record DelimiterChoice(char? Character, string Label)
{
    public static IReadOnlyList<DelimiterChoice> All { get; } =
    [
        new(',', "Comma"),
        new(';', "Semicolon"),
        new('\t', "Tab"),
        new('|', "Pipe"),
        new(null, "Detect from the header row"),
    ];

    public static DelimiterChoice For(char? character) =>
        All.FirstOrDefault(choice => choice.Character == character) ?? new(character, $"'{character}'");
}
