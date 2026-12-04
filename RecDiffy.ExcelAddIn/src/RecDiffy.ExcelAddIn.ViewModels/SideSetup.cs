using System.Text.Json.Serialization;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record SideSetup(string Alias, SourceSetup Source);
