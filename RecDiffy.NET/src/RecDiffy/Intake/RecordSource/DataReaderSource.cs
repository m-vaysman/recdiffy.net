using System.Data;
using System.Globalization;

namespace RecDiffy;

internal sealed partial class DataReaderSource(Func<IDataReader> open, TabularOptions options) : RecordSource
{
    // A set RowKeyColumn replaces the profile key. Null keeps the profile key.
    internal override IReadOnlyList<RawRecord> Materialize(string sideName, string rowKey, CancellationToken cancellation) =>
        ReadAll(sideName, rowKey, null, cancellation);

    internal override IReadOnlyList<RawRecord> Materialize(string sideName, string rowKey, IReadOnlyList<string>? declaredColumns, CancellationToken cancellation) =>
        ReadAll(sideName, rowKey, declaredColumns, cancellation);

    internal override Task<IReadOnlyList<RawRecord>> MaterializeAsync(string sideName, string rowKey, CancellationToken cancellation) =>
        Task.FromResult<IReadOnlyList<RawRecord>>(ReadAll(sideName, rowKey, null, cancellation));

    internal override Task<IReadOnlyList<RawRecord>> MaterializeAsync(string sideName, string rowKey, IReadOnlyList<string>? declaredColumns, CancellationToken cancellation) =>
        Task.FromResult<IReadOnlyList<RawRecord>>(ReadAll(sideName, rowKey, declaredColumns, cancellation));

    private RawRecord[] ReadAll(string sideName, string rowKey, IReadOnlyList<string>? declaredColumns, CancellationToken cancellation)
    {
        using var reader = open();
        return Read(reader, sideName, options.RowKeyColumn ?? rowKey, declaredColumns, cancellation);
    }

    // A file that ends inside the skipped header rows returns no records and no error.
    // A declared column the headers lack is refused before the first data row is read. Headers compare ordinally, as the
    // row's cells are keyed. A file with no headers to read is not checked.
    private RawRecord[] Read(IDataReader reader, string sideName, string rowKey, IReadOnlyList<string>? declaredColumns, CancellationToken cancellation)
    {
        foreach (var _ in Enumerable.Range(0, options.HeaderRowIndex))
        {
            if (reader.Read() is false)
                return [];
        }

        var headers = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
        // Named columns are already the header. Consuming a row here drops the first data record.
        if (headers[0] is "")
        {
            if (reader.Read() is false)
                return [];
            headers = [.. Enumerable.Range(0, reader.FieldCount).Select(index => InvariantText.Of(reader.GetValue(index)) ?? "")];
        }

        RequireColumns(sideName, declaredColumns, headers);
        return ReadBody(reader, sideName, rowKey, headers, cancellation);
    }

    private static void RequireColumns(string sideName, IReadOnlyList<string>? declaredColumns, string[] headers)
    {
        var present = headers.ToHashSet(StringComparer.Ordinal);
        InputError[] missing =
        [
            .. (declaredColumns ?? [])
                .Where(column => present.Contains(column) is false)
                .Select(column => new InputError("MissingColumn", $"The {sideName} input lacks column '{column}', which sources.{sideName}.columns declares.")),
        ];
        if (missing.Length > 0)
            throw new SourceInputException(missing);
    }
}
