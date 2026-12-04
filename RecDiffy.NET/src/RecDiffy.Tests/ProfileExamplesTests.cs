using System.Globalization;
using System.Text.RegularExpressions;
using RecDiffy.Results;

namespace RecDiffy.Tests;

// Runs every example in RecDiffy.NET/docs/PROFILE-EXAMPLES.md and checks that it prints the output the page shows under
// it, so the page cannot drift from the engine (#60).
public class ProfileExamplesTests
{
    public static TheoryData<string> ExampleIds => [.. ProfileExamplePage.Examples.Keys];

    [Theory]
    [MemberData(nameof(ExampleIds))]
    public void Each_example_prints_the_output_the_page_shows(string id)
    {
        var example = ProfileExamplePage.Examples[id];

        var printed = ProfileExamplePage.Print(example);

        Assert.True(
            string.Equals(printed, example.Expected, StringComparison.Ordinal),
            $"PROFILE-EXAMPLES.md example '{id}' printed:\n{printed}\n\nThe page shows:\n{example.Expected}");
    }

    [Fact]
    public void Every_profile_on_the_page_is_a_checked_example()
    {
        var examples = ProfileExamplePage.ExampleBlocks();

        var unmarked = ProfileExamplePage.ProfileBlocks().Where(line => examples.Contains(line) is false).ToArray();

        Assert.True(unmarked.Length == 0, $"PROFILE-EXAMPLES.md has a profile with no example marker at line {string.Join(", ", unmarked.Select(line => line + 1))}.");
    }
}
