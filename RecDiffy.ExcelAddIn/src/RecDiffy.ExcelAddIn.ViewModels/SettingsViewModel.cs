using CommunityToolkit.Mvvm.ComponentModel;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsStore _store;

    [ObservableProperty]
    private bool includeExactMatches;

    [ObservableProperty]
    private bool offersExplanation;

    [ObservableProperty]
    private string? problem;

    public SettingsViewModel()
        : this(new SessionSettings())
    {
    }

    public SettingsViewModel(ISettingsStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        var loaded = store.Load();
        (includeExactMatches, offersExplanation) = (loaded.IncludeExactMatches, loaded.OffersExplanation);
    }

    public AddInSettings ToSettings() => new(IncludeExactMatches, OffersExplanation);

    partial void OnIncludeExactMatchesChanged(bool value) => Save();

    partial void OnOffersExplanationChanged(bool value) => Save();

    private void Save() =>
        Problem = _store.Save(ToSettings()) is { } reason ? $"Your settings apply until Excel closes, but they couldn't be saved: {reason}" : null;
}
