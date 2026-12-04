namespace RecDiffy.ExcelAddIn.ViewModels;

public interface ICsvSources
{
    Task<CsvPeek> PeekAsync(CsvSource source, CancellationToken cancellationToken);
}
