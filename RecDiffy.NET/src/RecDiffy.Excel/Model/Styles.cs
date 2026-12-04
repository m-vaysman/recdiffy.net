namespace RecDiffy.Excel.Model;

internal static class Styles
{
    public static CellStyle Plain => CellStyle.Plain;

    public static CellStyle Bold { get; } = new(Bold: true);

    public static CellStyle Header { get; } = new(Bold: true, Color: Palette.White, Fill: Palette.Head, Wrap: true, VAlign: VerticalAlign.Center);

    public static CellStyle SubHeader { get; } = new(Bold: true, Fill: Palette.Sub, Align: HorizontalAlign.Center);

    public static CellStyle Title { get; } = new(Bold: true, Border: false, Size: 14);

    public static CellStyle Section { get; } = new(Bold: true, Border: false);

    public static CellStyle Muted { get; } = new(Color: Palette.Muted, Border: false);

    public static CellStyle Note { get; } = new(Italic: true, Color: Palette.Muted, Border: false);

    public static CellStyle Banner { get; } = new(Bold: true, Color: Palette.White, Fill: Palette.Head);

    public static CellStyle Band { get; } = new(Bold: true, Fill: Palette.Band);

    public static CellStyle Total { get; } = new(Bold: true, Fill: Palette.Sub);

    public static CellStyle Check { get; } = new(Align: HorizontalAlign.Center);

    public static CellStyle Link(string format) => new(Color: Palette.Link, Format: format);

    public static CellStyle Number(string format, bool bold = false) => new(Bold: bold, Format: format);

    public static CellStyle RootBreak { get; } = new(Bold: true, Color: Palette.BreakText, Fill: Palette.Break);

    public static CellStyle WithinTolerance { get; } = new(Bold: true, Color: Palette.ToleranceText, Fill: Palette.Tolerance);

    public static CellStyle Consequence { get; } = new(Italic: true, Color: Palette.AttributedText, Fill: Palette.Attributed);

    public static DiffStyle CheckPass { get; } = new(FontColor: Palette.OkText, Bold: true);

    public static DiffStyle CheckFail { get; } = new(FontColor: Palette.BreakText, Bold: true, Fill: Palette.Break);

    public static DiffStyle Red { get; } = new(FontColor: Palette.BreakText, Bold: true, Fill: Palette.Break);

    public static DiffStyle Amber { get; } = new(FontColor: Palette.ToleranceText, Bold: true, Fill: Palette.Tolerance);

    public static DiffStyle Grey { get; } = new(FontColor: Palette.Muted, Fill: Palette.Attributed);
}
