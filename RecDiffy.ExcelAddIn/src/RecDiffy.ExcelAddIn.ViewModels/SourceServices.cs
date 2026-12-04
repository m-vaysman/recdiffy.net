namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record SourceServices(IExcelSources Excel, ICsvSources Csv, IFileDialogs Dialogs);
