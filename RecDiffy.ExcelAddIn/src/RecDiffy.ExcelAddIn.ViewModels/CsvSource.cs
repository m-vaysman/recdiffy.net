using System.Text.Json.Serialization;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record CsvSource(string Path, bool HasHeader, char? Delimiter, char Quote, char Escape, string Encoding) : SourceSetup
{
    public static CsvSource At(string path) => new(path, HasHeader: true, Delimiter: ',', Quote: '"', Escape: '"', Encoding: "utf-8");
}
