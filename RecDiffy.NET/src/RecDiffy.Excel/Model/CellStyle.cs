namespace RecDiffy.Excel.Model;

internal sealed record CellStyle(
    bool Bold = false,
    bool Italic = false,
    bool Strike = false,
    bool Underline = false,
    string Color = Palette.Ink,
    string? Fill = null,
    string? Format = null,
    bool Border = true,
    bool Wrap = false,
    HorizontalAlign Align = HorizontalAlign.General,
    VerticalAlign VAlign = VerticalAlign.Bottom,
    double Size = 10)
{
    public static CellStyle Plain { get; } = new();

    public static CellStyle Bare { get; } = new(Border: false);
}
