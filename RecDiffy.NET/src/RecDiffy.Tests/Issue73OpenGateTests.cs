using System.Text.RegularExpressions;

namespace RecDiffy.Tests;

// Issue 73, one definition of "open". A rule fills a field, falls back or applies a documented default only when the row holds no
// cell for it, or the cell is a blank the source states. RowContext.EmptyReasonOf answers NeverWritten both for a field with no cell
// and for a cell a rule wrote with that reason, so a reader that asks only for the reason cannot tell them apart. The one helper
// SourceInputs.Open asks the row for the cell itself. This test searches the library and the trading pack for the name of that
// reason: only the files that define or rank the reason may name it, so a rule that decides from it fails here.
public class Issue73OpenGateTests
{
    private static readonly Regex Reason = new(@"\bNeverWritten\b", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));

    // A cast of the reason to a number, and a comparison of the reason or a call on it.
    private static readonly Regex Decides = new(
        @"\(\s*(?:byte|sbyte|short|ushort|int|uint|long|ulong|EmptyReason)\s*\)|EmptyReasonOf\([^()]*\)\s*(?:is\b|==|!=|<|>|\.)",
        RegexOptions.ExplicitCapture,
        TimeSpan.FromSeconds(5));

    private static readonly string[] MayName =
    [
        "RecDiffy/Model/EmptyReason.cs",
        "RecDiffy/Rules/EmptyReasonPrecedence.cs",
        "RecDiffy/Rules/RowContext.cs",
    ];

    private static readonly string[] Deciders =
    [
        "RecDiffy.RulePacks.Trading/EstablishedFeesFromNetRule.cs",
        "RecDiffy.RulePacks.Trading/SourcePartyLookup.cs",
    ];

    [Fact]
    public void No_code_decides_anything_from_the_reason_a_field_was_never_written()
    {
        var naming = Sources()
            .Where(file => Reason.IsMatch(file.Text))
            .Select(file => file.Relative)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(MayName.Order(StringComparer.Ordinal).ToArray(), naming, StringComparer.Ordinal);
    }

    [Fact]
    public void The_rules_that_fill_or_default_ask_the_one_open_helper()
    {
        var files = Sources().Where(file => Deciders.Contains(file.Relative, StringComparer.Ordinal)).ToArray();

        Assert.Equal(Deciders.Length, files.Length);
        Assert.All(files, file => Assert.Contains("SourceInputs.Open(", file.Text, StringComparison.Ordinal));
    }

    // A rule can decide from the reason without naming it, by comparing it with a number. In the two files that fill or default,
    // the reason is read only to be passed on, so it is never cast to a number, compared, or asked a question.
    [Fact]
    public void The_deciding_rules_read_the_reason_only_to_pass_it_on()
    {
        var files = Sources().Where(file => Deciders.Contains(file.Relative, StringComparer.Ordinal)).ToArray();

        var decided = files
            .SelectMany(file => Decides.Matches(file.Text).Select(match => file.Relative + ": " + match.Value))
            .ToArray();

        Assert.Equal(Deciders.Length, files.Length);
        Assert.Empty(decided);
    }

    [Fact]
    public void The_open_helper_asks_the_row_for_the_cell_and_accepts_only_no_cell_or_a_stated_blank()
    {
        var helper = Sources().Single(file => file.Relative is "RecDiffy.RulePacks.Trading/SourceInputs.cs").Text;
        var open = Regex.Match(helper, @"public static bool Open\((?<body>[^;]*);", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));

        Assert.True(open.Success);
        Assert.Contains("TryGetValue", open.Value, StringComparison.Ordinal);
        Assert.Contains("EmptyReason.BlankInSource", open.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("EmptyReasonOf", open.Value, StringComparison.Ordinal);
    }

    private static IReadOnlyList<(string Relative, string Text)> Sources()
    {
        var root = FindSource();
        return [.. new[] { "RecDiffy", "RecDiffy.RulePacks.Trading" }
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(root, project), "*.cs", SearchOption.AllDirectories))
            .Where(path => path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal) is false
                && path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal) is false)
            .Select(path => (Relative: Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/'), Text: CodeOnly(path)))];
    }

    private static string CodeOnly(string path) =>
        string.Join(Environment.NewLine, File.ReadAllLines(path).Where(line => line.TrimStart().StartsWith("//", StringComparison.Ordinal) is false));

    private static string FindSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && Directory.Exists(Path.Combine(dir.FullName, "RecDiffy.NET", "src", "RecDiffy")) is false)
            dir = dir.Parent;
        return dir is null ? throw new DirectoryNotFoundException("library source") : Path.Combine(dir.FullName, "RecDiffy.NET", "src");
    }
}
