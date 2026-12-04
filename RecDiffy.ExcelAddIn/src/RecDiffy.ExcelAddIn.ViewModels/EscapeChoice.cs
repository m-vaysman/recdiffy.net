namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record EscapeChoice(bool DoublesQuote, char Character, string Label)
{
    public static IReadOnlyList<EscapeChoice> All { get; } =
    [
        new(true, '"', "Doubled quote"),
        new(false, '\\', "Backslash (\\)"),
    ];

    public static EscapeChoice For(char escape, char quote) =>
        escape == quote ? All[0] : All.FirstOrDefault(choice => choice.Character == escape) ?? new(false, escape, $"'{escape}'");

    public char EscapeFor(char quote) => DoublesQuote ? quote : Character;
}
