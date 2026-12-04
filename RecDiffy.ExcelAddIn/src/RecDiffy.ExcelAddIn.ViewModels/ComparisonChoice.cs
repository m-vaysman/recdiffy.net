namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record ComparisonChoice(ComparisonKind Kind, string Label)
{
    public static IReadOnlyList<ComparisonChoice> All { get; } =
    [
        new(ComparisonKind.Exact, "Exact"),
        new(ComparisonKind.Absolute, "Within an amount"),
        new(ComparisonKind.Relative, "Within a percentage"),
        new(ComparisonKind.AbsoluteOrRelative, "Within an amount or a percentage"),
        new(ComparisonKind.Days, "Within a number of days"),
    ];

    private static readonly IReadOnlyDictionary<FieldType, IReadOnlyList<ComparisonChoice>> ByType =
        Enum.GetValues<FieldType>().ToDictionary(type => type, type => (IReadOnlyList<ComparisonChoice>)[.. All.Where(choice => RulesProfiles.KindsFor(type).Contains(choice.Kind))]);

    public static IReadOnlyList<ComparisonChoice> For(FieldType type) => ByType[type];
}
