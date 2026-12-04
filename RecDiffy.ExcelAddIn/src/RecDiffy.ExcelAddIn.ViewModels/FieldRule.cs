namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record FieldRule(string Name, string? LeftColumn, string? RightColumn, FieldType Type, FieldRole Role, int Scale, IReadOnlyList<string> DateFormats);
