namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record RulesState(IReadOnlyList<FieldRule> Fields, IReadOnlyList<PassRule> Passes, IReadOnlyList<ComparisonRule> Comparisons)
{
    public static RulesState Empty { get; } = new([], [], []);
}
