namespace RecDiffy.ExcelAddIn.ViewModels;

public interface IFileDialogs
{
    string? ChooseWorkbook(string title);

    string? ChooseCsvFile(string title);
}
