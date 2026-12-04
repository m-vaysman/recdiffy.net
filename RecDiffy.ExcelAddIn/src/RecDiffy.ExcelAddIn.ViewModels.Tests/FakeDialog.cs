using System.Globalization;
using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn.ViewModels.Tests;

internal sealed class FakeDialog(string? path) : IFileDialogs
{
    public int Shown { get; private set; }

    public string? ChooseWorkbook(string title)
    {
        Shown++;
        return path;
    }

    public string? ChooseCsvFile(string title)
    {
        Shown++;
        return path;
    }
}
