using System.Globalization;

namespace RecDiffy.ExcelAddIn.ViewModels;

public interface IResultOutput
{
    Task<WriteOutcome> WriteAsync(ResultSheet sheet, IProgress<WriteProgress> progress, CancellationToken cancellationToken);
}
