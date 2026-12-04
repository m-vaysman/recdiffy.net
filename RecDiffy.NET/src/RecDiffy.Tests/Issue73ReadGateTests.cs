using System.Text.RegularExpressions;

namespace RecDiffy.Tests;

// Issue 73, acceptance criterion G3, checked by search as the ban on string.Join is. In a profile of format version 2 a
// condition on a field compares the field's typed value, and no rule decides at run time whether a name is a field or a column.
// WhenMatcher.Text is the one reader that does both: it takes the field's display string and falls back to a raw column. So the
// test lists every file that calls WhenMatcher or WhenTruth, and says for each why it is still there. A new caller fails the
// test. Removing a caller from the open list fails it too, so the list can only shrink.
public class Issue73ReadGateTests
{
    private static readonly Regex Call = new(@"\b(?:WhenMatcher|WhenTruth)\.[A-Z]", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));

    private static readonly Regex LegacyCall = new(@"\bSourceInputs\.Legacy(?:Text|Number)\(", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));

    private static readonly Regex LegacyCallWithCompiledRead = new(@"\bSourceInputs\.Legacy(?:Text|Number)\((?:[^()]|\([^()]*\))*,\s*(?:read|readings)\)", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));

    // The three format version 1 arms of the replaced trading rules. Each passes the rule's compiled read, which is null on that arm, and the copy throws when it is not.
    private static readonly string[] LegacyReadCallers =
    [
        "RecDiffy.RulePacks.Trading/SourceCashToPerspectiveRule.cs",
        "RecDiffy.RulePacks.Trading/SourcePartyLookup.cs",
        "RecDiffy.RulePacks.Trading/SourceSideResolveRule.cs",
    ];

    // Format version 1 only. Version 2 runs the typed conditions, which the compiled profile builds once.
    private static readonly string[] FormatOneOnly =
    [
        "RecDiffy/Intake/Intake.cs",
        "RecDiffy/Diff/FieldDiffer.cs",
        "RecDiffy/Rules/WhenTruth.cs",
    ];

    // Replaced and obsolete. No registration selects them, so no profile of either format reaches them. Each rule class in these files is tagged [Obsolete], which a test below checks.
    private static readonly string[] ObsoleteOnly =
    [
        "RecDiffy.RulePacks.Trading/CashToPerspectiveRule.cs",
        "RecDiffy.RulePacks.Trading/CultureSideResolveRule.cs",
        "RecDiffy.RulePacks.Trading/PartyRules.cs",
        "RecDiffy.RulePacks.Trading/SideResolveRule.cs",
        "RecDiffy.RulePacks.Trading/Treasury32ndsRule.cs",
    ];

    // A registered rule that reads an argument per row, field first and then column, in format version 2. Version 2 decides it at
    // compile (decision D6), so a rule that reads through WhenMatcher or WhenTruth is a defect. The list is empty and stays empty:
    // a file that calls them must be named above, and a registered rule is never one of those.
    private static readonly string[] OpenInFormatTwo = [];

    private static readonly string[] TypedEvaluators =
    [
        "RecDiffy/Rules/TypedWhen.cs",
        "RecDiffy/Rules/TypedWhenTruth.cs",
    ];

    [Fact]
    public void Every_caller_of_the_text_matching_conditions_is_named_here()
    {
        var found = Sources()
            .Where(file => file.Relative is not "RecDiffy/Rules/WhenMatcher.cs" && Call.IsMatch(file.Text))
            .Select(file => file.Relative)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var named = FormatOneOnly.Concat(ObsoleteOnly).Concat(OpenInFormatTwo).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(named, found, StringComparer.Ordinal);
    }

    [Fact]
    public void A_named_file_is_still_a_caller()
    {
        var callers = Sources().Where(file => Call.IsMatch(file.Text)).Select(file => file.Relative).ToHashSet(StringComparer.Ordinal);

        var gone = FormatOneOnly.Concat(ObsoleteOnly).Concat(OpenInFormatTwo).Where(file => callers.Contains(file) is false).ToArray();

        Assert.True(gone.Length == 0, "No longer a caller, so remove it from the list: " + string.Join(", ", gone));
    }

    [Fact]
    public void Every_caller_of_the_copy_of_the_text_matching_read_is_named_here()
    {
        var found = Sources()
            .Where(file => LegacyCall.IsMatch(file.Text))
            .Select(file => file.Relative)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(LegacyReadCallers.Order(StringComparer.Ordinal).ToArray(), found, StringComparer.Ordinal);
    }

    [Fact]
    public void Every_call_of_the_copy_of_the_text_matching_read_passes_the_compiled_read_of_its_rule()
    {
        var calls = Sources().Where(file => LegacyReadCallers.Contains(file.Relative, StringComparer.Ordinal)).ToArray();

        Assert.Equal(LegacyReadCallers.Length, calls.Length);
        Assert.All(calls, file => Assert.Equal(LegacyCall.Matches(file.Text).Count, LegacyCallWithCompiledRead.Matches(file.Text).Count));
    }

    [Fact]
    public void The_typed_conditions_read_neither_a_display_string_nor_the_text_matching_conditions()
    {
        var typed = Sources().Where(file => TypedEvaluators.Contains(file.Relative, StringComparer.Ordinal)).ToArray();

        Assert.Equal(TypedEvaluators.Length, typed.Length);
        Assert.All(typed, file =>
        {
            Assert.DoesNotContain(".Display(", file.Text, StringComparison.Ordinal);
            Assert.DoesNotContain("WhenMatcher", file.Text, StringComparison.Ordinal);
            Assert.False(Regex.IsMatch(file.Text, @"(?<!Typed)WhenTruth\.", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5)), file.Relative);
        });
    }

    [Fact]
    public void The_typed_conditions_read_a_raw_cell_only_for_a_subject_that_is_a_source_column()
    {
        var truth = Sources().Single(file => file.Relative is "RecDiffy/Rules/TypedWhenTruth.cs").Text;
        var raw = Regex.Matches(truth, @"\.Raw\b", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5));

        var line = Assert.Single(raw);
        var before = truth[..line.Index];
        Assert.Equal("OfColumn", Regex.Matches(before, @"private static Truth (?<name>\w+)\(", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5)).Last().Groups["name"].Value);
    }

    [Fact]
    public void The_conditions_of_a_compiled_rule_and_of_a_compared_field_are_typed_by_the_compiled_profile()
    {
        var intake = Sources().Single(file => file.Relative is "RecDiffy/Intake/Intake.cs").Text;
        var evidence = Sources().Single(file => file.Relative is "RecDiffy/Diff/FieldDifferEvidence.cs").Text;
        var reconciler = Sources().Single(file => file.Relative is "RecDiffy/Reconciler.cs").Text;

        Assert.Contains("TypedWhenTruth.Of(rule.Typed, row)", intake, StringComparison.Ordinal);
        Assert.Contains("TypedWhenTruth.Applies(step.ApplicableTyped", evidence, StringComparison.Ordinal);
        Assert.Contains("TypedWhenTruth.Grants(step.ToleranceTyped", evidence, StringComparison.Ordinal);
        Assert.Contains("TypedWhenTruth.Routes(typed, row.Context)", reconciler, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_rule_class_in_a_file_that_only_obsolete_code_reads_through_is_obsolete()
    {
        var trading = typeof(RecDiffy.RulePacks.Trading.TradingRulePack).Assembly.GetTypes();
        var declared = Sources()
            .Where(file => ObsoleteOnly.Contains(file.Relative, StringComparer.Ordinal))
            .SelectMany(file => Regex.Matches(file.Text, @"\b(?:class|record|struct)\s+(?<name>\w+)", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(5)).Select(match => (file.Relative, Name: match.Groups["name"].Value)))
            .ToArray();

        Assert.NotEmpty(declared);
        var notObsolete = declared
            .Where(entry => trading.Where(type => string.Equals(type.Name, entry.Name, StringComparison.Ordinal) && typeof(RecDiffy.Rules.INormalizationRule).IsAssignableFrom(type)).Any(type => Attribute.IsDefined(type, typeof(ObsoleteAttribute)) is false))
            .Select(entry => entry.Relative + ": " + entry.Name)
            .ToArray();

        Assert.True(notObsolete.Length == 0, "Not tagged [Obsolete]: " + string.Join(", ", notObsolete));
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

    // Comments say what a line is for, and are not code that calls anything.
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
