namespace RecDiffy.Excel.Model;

internal static class Formats
{
    public const string Amount = "#,##0.00;(#,##0.00);\"-\"";
    public const string Quantity = "#,##0;(#,##0);\"-\"";
    public const string Count = "#,##0;-#,##0;\"-\"";
    public const string SignedCount = "+#,##0;-#,##0;\"-\"";
    public const string Percent = "0.0%";
    public const string Date = "yyyy-mm-dd";
    public const string Integer = "0";
    public const string Price = "General";
}
