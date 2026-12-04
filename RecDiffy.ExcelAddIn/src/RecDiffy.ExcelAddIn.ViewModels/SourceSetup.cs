using System.Text.Json.Serialization;

namespace RecDiffy.ExcelAddIn.ViewModels;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(NoSource), "none")]
[JsonDerivedType(typeof(WorkbookSource), "workbook")]
[JsonDerivedType(typeof(CsvSource), "csv")]
public abstract record SourceSetup;
