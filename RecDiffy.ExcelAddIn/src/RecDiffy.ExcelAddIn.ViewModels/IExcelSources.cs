namespace RecDiffy.ExcelAddIn.ViewModels;

public interface IExcelSources
{
    Task<RangeChoice> PickRangeAsync(string workbookPath, string prompt, CancellationToken cancellationToken);

    Task<RangeChoice> PickOpenRangeAsync(string prompt, CancellationToken cancellationToken);

    Task<SourceRead> ReadAsync(ExcelRangePick range, IProgress<double> progress, CancellationToken cancellationToken);
}
