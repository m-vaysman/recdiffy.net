using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RecDiffy.Capacity;

// Source-generated so the report also serializes under Native AOT, where reflection-based System.Text.Json is off.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(CapacityReport))]
internal sealed partial class CapacityJsonContext : JsonSerializerContext;

internal static class ReportFiles
{
    public const string ResultsName = "results.json";
    public const string MarkdownName = "report.md";
    public const string HtmlName = "report.html";

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static (string Results, string Markdown, string Html) Write(string folder, CapacityReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var results = Path.Combine(folder, ResultsName);
        File.WriteAllText(results, JsonSerializer.Serialize(report, CapacityJsonContext.Default.CapacityReport), Utf8);

        var json = File.ReadAllText(results);
        var markdown = Path.Combine(folder, MarkdownName);
        File.WriteAllText(markdown, MarkdownReport.Render(json), Utf8);
        var html = Path.Combine(folder, HtmlName);
        var page = HtmlReport.Render(json);
        if (!string.Equals(page, HtmlReport.Render(json), StringComparison.Ordinal))
            throw new InvalidOperationException("The HTML report is not deterministic: one results.json gave two pages.");
        File.WriteAllText(html, page, Utf8);
        return (results, markdown, html);
    }
}
