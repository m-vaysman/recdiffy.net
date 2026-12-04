using System.Data;
using System.Globalization;
using RecDiffy.ExcelAddIn.ViewModels;

namespace RecDiffy.ExcelAddIn.ViewModels.Tests;

internal sealed class FakeSettingsStore(AddInSettings loaded, string? saveProblem = null) : ISettingsStore
{
    public List<AddInSettings> Saved { get; } = [];

    public AddInSettings Load() => loaded;

    public string? Save(AddInSettings settings)
    {
        Saved.Add(settings);
        return saveProblem;
    }
}
