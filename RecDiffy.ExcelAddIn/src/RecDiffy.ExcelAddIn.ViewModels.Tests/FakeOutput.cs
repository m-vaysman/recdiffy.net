using System.Data;
using System.Globalization;
using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn.ViewModels.Tests;

internal sealed class FakeOutput(Func<ResultSheet, IProgress<WriteProgress>, CancellationToken, Task<WriteOutcome>> write) : IResultOutput
{
    public List<ResultSheet> Sheets { get; } = [];

    public static FakeOutput Writing() =>
        new((sheet, _, _) => Task.FromResult<WriteOutcome>(new WriteOutcome.Completed("Book2", [sheet.Name], sheet.Results)));

    public static FakeOutput Returning(WriteOutcome outcome) => new((_, _, _) => Task.FromResult(outcome));

    public Task<WriteOutcome> WriteAsync(ResultSheet sheet, IProgress<WriteProgress> progress, CancellationToken cancellationToken)
    {
        Sheets.Add(sheet);
        return write(sheet, progress, cancellationToken);
    }
}
