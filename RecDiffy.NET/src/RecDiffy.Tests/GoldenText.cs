using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

// Compares text with a committed golden file, line by line. The golden file is only ever read.
internal static class GoldenText
{
    private const int ListedLines = 12;

    public static IReadOnlyList<string> Lines(string text) => Content(text.Split('\n'));

    public static IReadOnlyList<string> Read(string path) => Content(File.ReadAllLines(path));

    // Null when the lines equal the golden file. Otherwise the message a failing test shows.
    public static string? Check(IReadOnlyList<string> actual, string goldenPath, string actualPath)
    {
        var golden = File.Exists(goldenPath) ? Read(goldenPath) : null;
        var difference = golden is null ? null : Difference(golden, actual);
        if (golden is not null && difference is null)
            return null;
        Directory.CreateDirectory(Path.GetDirectoryName(actualPath) ?? ".");
        File.WriteAllText(actualPath, string.Join('\n', [.. actual, ""]));
        var accept = string.Join('\n',
            "Accept it by hand: review the text this run wrote to",
            $"  {actualPath}",
            "copy that file over",
            $"  {goldenPath}",
            "and commit the golden file with the change. Nothing rewrites the golden file for you.");
        return golden is null
            ? $"The golden file {goldenPath} is missing.\n{accept}"
            : $"The engine's result differs from the golden file.\n{difference}\nCompare the two files below to see every difference. If the change is not intended, the engine's behavior has moved: find what moved it. If it is intended:\n{accept}";
    }

    // The first lines that differ, by position. Null when the two are the same.
    public static string? Difference(IReadOnlyList<string> golden, IReadOnlyList<string> actual)
    {
        int[] differing = [.. Enumerable.Range(0, Math.Max(golden.Count, actual.Count)).Where(index => At(golden, index) != At(actual, index))];
        if (differing.Length is 0)
            return null;
        var differ = differing.Length is 1 ? " differs" : "s differ";
        return $"{differing.Length.ToInvariant()} line{differ}, of {golden.Count.ToInvariant()} in the golden file and {actual.Count.ToInvariant()} now. The first {Math.Min(differing.Length, ListedLines).ToInvariant()}:"
            + string.Concat(differing.Take(ListedLines).Select(index =>
                $"\nline {(index + 1).ToInvariant()}\n  golden: {At(golden, index) ?? "<no line>"}\n  actual: {At(actual, index) ?? "<no line>"}"));
    }

    private static string? At(IReadOnlyList<string> lines, int index) => index < lines.Count ? lines[index] : null;

    // Every line counts, comments too, so the file a person copies over the golden file is the whole file. Line endings
    // and blank lines at the end do not count.
    private static string[] Content(IEnumerable<string> lines)
    {
        string[] trimmed = [.. lines.Select(line => line.TrimEnd('\r'))];
        return trimmed[..(Array.FindLastIndex(trimmed, line => line.Length > 0) + 1)];
    }
}
