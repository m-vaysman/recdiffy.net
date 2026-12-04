namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record RoleChoice(FieldRole Role, string Label)
{
    public static IReadOnlyList<RoleChoice> All { get; } =
    [
        new(FieldRole.Key, "Key"),
        new(FieldRole.Economic, "Compared"),
        new(FieldRole.Text, "Carried"),
    ];
}
