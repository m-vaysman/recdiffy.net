using System.Diagnostics.CodeAnalysis;

namespace RecDiffy.Tests.ApiShapes;

#pragma warning disable MA0016, MA0095
public static class Generic
{
    public static Dictionary<T, string?> Index<T>(T key, string? note, List<string?> rest)
        where T : struct => [];

    public static T? Maybe<T>(Dictionary<string, T?>? source, KeyValuePair<string?, T> pair, KeyValuePair<T?, string?> after)
        where T : struct => null;

    public static void Sorted<T>(T first, IReadOnlyList<T?> rest)
        where T : class, IComparable<T?> => _ = (first, rest);

    public static void Formatted<T>(T value)
        where T : IFormattable? => _ = value;
}
