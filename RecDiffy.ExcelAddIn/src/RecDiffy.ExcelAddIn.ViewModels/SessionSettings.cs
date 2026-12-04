using CommunityToolkit.Mvvm.ComponentModel;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed class SessionSettings : ISettingsStore
{
    private AddInSettings _settings = AddInSettings.Default;

    public AddInSettings Load() => _settings;

    public string? Save(AddInSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        return null;
    }
}
