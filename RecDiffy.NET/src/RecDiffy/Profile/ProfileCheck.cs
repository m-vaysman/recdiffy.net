using System.Globalization;

namespace RecDiffy;

/// <summary>Pre-flight checks of a profile against the files it will read, before any row is read.</summary>
public static class ProfileCheck
{
    /// <summary>
    /// Lists every source column the profile reads that a side's headers lack, once per side and column, in the order the
    /// profile first reads it, each with the closest header as a suggestion when one is close.
    /// </summary>
    /// <remarks>
    /// A rule's <c>from</c> parameter is a column for every rule. Other parameters hold columns only for some rules, so
    /// <paramref name="columnParameters"/> names them by rule ID; a rule pack supplies its own. A <c>when</c> field that is
    /// not a declared field is read as a column. Headers compare ordinally, as the engine reads them.
    /// </remarks>
    public static IReadOnlyList<MissingColumn> AgainstHeaders(
        ProfileDocument document,
        IReadOnlyCollection<string> leftHeaders,
        IReadOnlyCollection<string> rightHeaders,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? columnParameters = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(leftHeaders);
        ArgumentNullException.ThrowIfNull(rightHeaders);
        var parameters = columnParameters ?? new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var declared = document.Fields.Select(field => field.Name).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. Missing(Side.Left, Reads(document, "left", declared, parameters), leftHeaders),
            .. Missing(Side.Right, Reads(document, "right", declared, parameters), rightHeaders),
        ];
    }

    private static IEnumerable<(string Column, string Location)> Reads(
        ProfileDocument document,
        string side,
        IReadOnlySet<string> declared,
        IReadOnlyDictionary<string, IReadOnlyList<string>> parameters)
    {
        var rowKey = document.SourceKeys.TryGetValue(side, out var key) && key.Length > 0
            ? [(key, $"sources.{side}.rowKey")]
            : Array.Empty<(string, string)>();
        var rules = document.Normalization.TryGetValue(side, out var normalization)
            ? ProfileValidation.Phases(normalization)
                .SelectMany(phase => phase.Calls.SelectMany((call, index) => RuleReads($"normalization.{side}.{phase.Phase}[{index.ToString(CultureInfo.InvariantCulture)}]", call, declared, parameters)))
            : [];
        var declaredColumns = document.SourceColumns.TryGetValue(side, out var columns)
            ? columns.Select((column, index) => (column, $"sources.{side}.columns[{index.ToString(CultureInfo.InvariantCulture)}]"))
            : [];
        return [.. rowKey, .. rules, .. declaredColumns];
    }

    private static IEnumerable<(string Column, string Location)> RuleReads(
        string location,
        RuleCall call,
        IReadOnlySet<string> declared,
        IReadOnlyDictionary<string, IReadOnlyList<string>> parameters)
    {
        string[] names = ["from", .. parameters.GetValueOrDefault(call.Rule) ?? []];
        var columns = names
            .Distinct(StringComparer.Ordinal)
            .Where(call.Strings.ContainsKey)
            .Select(name => (call.Strings[name], $"{location}.{name}"));
        var when = call.When is { } condition && !declared.Contains(condition.Field)
            ? [(condition.Field, $"{location}.when.field")]
            : Array.Empty<(string, string)>();
        return [.. columns, .. when];
    }

    // The same missing column is reported once, at the first place the profile reads it.
    private static IEnumerable<MissingColumn> Missing(Side side, IEnumerable<(string Column, string Location)> reads, IReadOnlyCollection<string> headers)
    {
        var present = headers.ToHashSet(StringComparer.Ordinal);
        return reads
            .Where(read => !present.Contains(read.Column))
            .DistinctBy(read => read.Column, StringComparer.Ordinal)
            .Select(read => new MissingColumn(side, read.Column, read.Location, HeaderSimilarity.Closest(read.Column, headers)));
    }
}
