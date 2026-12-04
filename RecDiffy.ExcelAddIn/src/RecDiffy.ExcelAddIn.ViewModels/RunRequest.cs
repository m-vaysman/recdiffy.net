using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record RunRequest(ProfileDocument Profile, RunSide Left, RunSide Right)
{
    private const string DateRule = "date.parse";

    public static string NameOf(Side side) => side switch
    {
        Side.Left => "left",
        Side.Right => "right",
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "A side is left or right."),
    };

    public IReadOnlySet<string> DateColumns(Side side) =>
        Profile.Normalization.GetValueOrDefault(NameOf(side)) is { } rules
            ? rules.Parse
                .Where(call => string.Equals(call.Rule, DateRule, StringComparison.Ordinal))
                .Select(call => call.Strings.GetValueOrDefault("from"))
                .OfType<string>()
                .ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
}
