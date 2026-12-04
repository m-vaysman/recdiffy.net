using System.Globalization;
using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn.ViewModels.Tests;

internal sealed class FakeCsv(Func<CsvSource, Task<CsvPeek>> peek) : ICsvSources
{
    public static SourcePreview Preview { get; } = new(["Ref", "Quantity"], [["T-1", "10"], ["T-2", "20"]], 2);

    public List<CsvSource> Peeked { get; } = [];

    public static FakeCsv Reading() => new(_ => Task.FromResult<CsvPeek>(new CsvPeek.Read(Preview)));

    public Task<CsvPeek> PeekAsync(CsvSource source, CancellationToken cancellationToken)
    {
        Peeked.Add(source);
        return peek(source);
    }
}
