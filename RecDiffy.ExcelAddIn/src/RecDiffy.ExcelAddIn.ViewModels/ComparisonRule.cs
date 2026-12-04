namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record ComparisonRule(string Field, ComparisonKind Kind, decimal? Absolute, decimal? Relative, int? Days);
