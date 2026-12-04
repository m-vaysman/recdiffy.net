namespace RecDiffy;

// A column that sources.<side>.columns declares must be in the input, whatever kind of source supplies it. A data reader checks
// its headers before it reads a row. The other sources have no header, so in a profile of format version 2 the check reads the
// cells of the first row, which every row of one source shares. A source with no rows has no columns to check. A profile of
// any other format version reads an in-memory source as it always did.
internal static class DeclaredColumnCheck
{
    public static void Require(CompiledProfile profile, IReadOnlyList<RawRecord> left, IReadOnlyList<RawRecord> right)
    {
        InputError[] missing = profile.FormatVersion is 2
            ? [.. Missing(profile, "left", left), .. Missing(profile, "right", right)]
            : [];
        if (missing.Length > 0)
            throw new SourceInputException(missing);
    }

    private static IEnumerable<InputError> Missing(CompiledProfile profile, string side, IReadOnlyList<RawRecord> rows) =>
        rows is [var first, ..] && profile.Document.SourceColumns.TryGetValue(side, out var declared)
            ? declared
                .Where(column => first.Cells.ContainsKey(column) is false)
                .Select(column => new InputError("MissingColumn", $"The {side} input lacks column '{column}', which sources.{side}.columns declares."))
            : [];
}
