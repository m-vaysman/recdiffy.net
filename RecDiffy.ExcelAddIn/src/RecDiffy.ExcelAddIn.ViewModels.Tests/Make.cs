using System.Globalization;
using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn.ViewModels.Tests;

internal static class Make
{
    public static CultureInfo ExcelCulture { get; } = CultureInfo.GetCultureInfo("en-US");

    public static SideViewModel Side(string side, IExcelSources excel, IFileDialogs dialogs, ICsvSources? csv = null) =>
        new(side, new SourceServices(excel, csv ?? FakeCsv.Reading(), dialogs), CultureChoice.Of(ExcelCulture));

    public static SourcesViewModel Sources(IExcelSources excel, IFileDialogs dialogs, ICsvSources? csv = null) =>
        new(new SourceServices(excel, csv ?? FakeCsv.Reading(), dialogs), ExcelCulture);
}
