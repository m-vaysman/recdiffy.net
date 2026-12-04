using CommunityToolkit.Mvvm.ComponentModel;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record AddInSettings(bool IncludeExactMatches, bool OffersExplanation)
{
    public static AddInSettings Default { get; } = new(IncludeExactMatches: true, OffersExplanation: true);
}
