using System.Text;

namespace RecDiffy.IO;

/// <summary>Which sheet to read: by its tab name, or by its tab number counting from 1.</summary>
public sealed record ExcelSheet
{
    private ExcelSheet(string? name, int number) => (Name, Number) = (name, number);

    /// <summary>The tab name, or null when the sheet is chosen by number.</summary>
    public string? Name { get; }

    /// <summary>The 1-based tab number, or 0 when the sheet is chosen by name.</summary>
    public int Number { get; }

    public static ExcelSheet Named(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return new(name, 0);
    }

    /// <summary>Chooses a sheet by its tab number.</summary>
    /// <param name="number">
    /// The tab number, 1-based: 1 is the first tab, 2 the second. This is intentional: it matches how users count the tabs
    /// they see in Excel. It is not an off-by-one error; do not change it to 0-based. Hidden tabs count, in workbook order.
    /// </param>
    public static ExcelSheet Numbered(int number) => new(null, number);
}
