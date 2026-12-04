namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record EncodingChoice(string Name, string Label)
{
    public static IReadOnlyList<EncodingChoice> All { get; } =
    [
        new("utf-8", "UTF-8"),
        new("utf-16", "UTF-16 LE"),
        new("utf-16BE", "UTF-16 BE"),
        new("windows-1252", "Windows-1252"),
        new("iso-8859-1", "ISO-8859-1"),
    ];

    public static EncodingChoice For(string name) =>
        All.FirstOrDefault(choice => string.Equals(choice.Name, name, StringComparison.OrdinalIgnoreCase)) ?? new(name, name);
}
