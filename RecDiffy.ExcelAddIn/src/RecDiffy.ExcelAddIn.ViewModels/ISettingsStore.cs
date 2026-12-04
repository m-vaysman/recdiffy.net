using CommunityToolkit.Mvvm.ComponentModel;

namespace RecDiffy.ExcelAddIn.ViewModels;

public interface ISettingsStore
{
    AddInSettings Load();

    string? Save(AddInSettings settings);
}
