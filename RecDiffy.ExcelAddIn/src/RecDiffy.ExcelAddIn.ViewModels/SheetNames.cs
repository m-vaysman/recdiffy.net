using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public static class SheetNames
{
    public const int MaxLength = 31;

    private const string Fallback = "RecDiffy";

    private const string Reserved = "History";

    public static string Base(DateTimeOffset readAt) =>
        string.Create(CultureInfo.InvariantCulture, $"RecDiffy {readAt:yyyy-MM-dd HH.mm}");

    public static IReadOnlyList<string> ForPages(string wanted, int pages, IEnumerable<string> taken)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(taken);
        ArgumentOutOfRangeException.ThrowIfLessThan(pages, 1);
        IReadOnlyList<string> others = [.. taken];
        return Enumerable.Range(0, pages).Aggregate(
            ImmutableArray<string>.Empty,
            (names, _) => names.Add(Unique(wanted, [.. others, .. names])));
    }

    public static string Unique(string wanted, IEnumerable<string> taken)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(taken);
        var used = taken.Append(Reserved).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var clean = Clean(wanted);
        return Enumerable.Range(1, int.MaxValue)
            .Select(number => number == 1 ? Fit(clean, string.Empty) : Fit(clean, string.Create(CultureInfo.InvariantCulture, $" ({number})")))
            .First(name => !used.Contains(name));
    }

    private static string Clean(string name)
    {
        var replaced = string.Concat(name.Select(character => character is ':' or '\\' or '/' or '?' or '*' or '[' or ']' || char.IsControl(character) ? '-' : character));
        var trimmed = replaced.Trim().Trim('\'').Trim();
        return trimmed.Length == 0 ? Fallback : trimmed;
    }

    private static string Fit(string name, string suffix) =>
        name.Length + suffix.Length <= MaxLength
            ? name + suffix
            : name[..(MaxLength - suffix.Length)].TrimEnd().TrimEnd('\'') + suffix;
}
