using System.Globalization;
using ExcelDna.Integration;

namespace RecDiffy.ExcelAddIn;

public readonly record struct SourceCell(object? Value, string? Error = null)
{
    public static SourceCell Empty { get; } = new(null);

    public static SourceCell Failed(string error) => new(null, error);
}
