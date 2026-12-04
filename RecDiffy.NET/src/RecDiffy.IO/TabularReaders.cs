using System.Data;
using System.Globalization;
using Sylvan.Data.Csv;
using Sylvan.Data.Excel;

namespace RecDiffy.IO;

// Opens Sylvan readers and hands them to the engine with their columns named. No parsing logic of our own.
// IDISP001 cannot follow ownership here: every reader created is returned inside a NamedColumns, which disposes it
// (the CSV reader also owns its StreamReader), or is disposed by Owned when the wrapping fails.
#pragma warning disable IDISP001
internal static class TabularReaders
{
    public static IDataReader Csv(Stream stream, CsvOptions options, bool ownsStream)
    {
        var text = new StreamReader(stream, options.Encoding, detectEncodingFromByteOrderMarks: false, bufferSize: -1, leaveOpen: !ownsStream);
        return Owned(text, () =>
        {
            var reader = CsvDataReader.Create(text, new CsvDataReaderOptions
            {
                HasHeaders = options.HasHeader,
                Delimiter = options.Delimiter.Character,
                Quote = options.Quote,
                Escape = options.Escape,
                OwnsReader = true,
            });
            return Owned(reader, () => new NamedColumns(reader, Names(reader, options.HasHeader, "the CSV file")));
        });
    }

    public static IDataReader Excel(string path, ExcelOptions options)
    {
        var workbook = ExcelDataReader.Create(path, Options(options, ownsStream: true));
        return Owned(workbook, () => Sheet(workbook, options, $"'{path}'"));
    }

    public static IDataReader Excel(Stream stream, ExcelFormat format, ExcelOptions options)
    {
        var workbook = ExcelDataReader.Create(stream, Workbook(format), Options(options, ownsStream: false));
        return Owned(workbook, () => Sheet(workbook, options, "the stream"));
    }

    public static IReadOnlyList<string> SheetNames(string path)
    {
        using var workbook = ExcelDataReader.Create(path, new ExcelDataReaderOptions { ReadHiddenWorksheets = true });
        return [.. workbook.WorksheetNames];
    }

    // The dynamic schemas keep each cell as the workbook stores it: a number, a date or text. Sylvan's default schema
    // reads every cell as a string, which would turn a date into a serial number or locale-formatted text.
    private static ExcelDataReaderOptions Options(ExcelOptions options, bool ownsStream) => new()
    {
        Schema = options.HasHeader ? ExcelSchema.Dynamic : ExcelSchema.DynamicNoHeaders,
        ReadHiddenWorksheets = true,
        OwnsStream = ownsStream,
    };

    private static ExcelWorkbookType Workbook(ExcelFormat format) => format switch
    {
        ExcelFormat.Xlsx => ExcelWorkbookType.ExcelXml,
        ExcelFormat.Xlsb => ExcelWorkbookType.ExcelBinary,
        ExcelFormat.Xls => ExcelWorkbookType.Excel,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "An Excel format is Xlsx, Xlsb or Xls."),
    };

    private static NamedColumns Sheet(ExcelDataReader workbook, ExcelOptions options, string source)
    {
        var names = workbook.WorksheetNames.ToArray();
        var sheet = options.Sheet switch
        {
            { Name: { } name } when names.Contains(name, StringComparer.Ordinal) => name,
            { Name: { } name } => throw new ArgumentException($"Sheet '{name}' was not found in {source}. {List(names)}", nameof(options)),
            // Intentional 1-based to 0-based conversion: sheet 1 is the first tab, as users count tabs in Excel. Do not remove.
            { Number: var number } when number >= 1 && number <= names.Length => names[number - 1],
            { Number: var number } => throw new ArgumentOutOfRangeException(nameof(options), number, $"Sheet number {number.ToString(CultureInfo.InvariantCulture)} is out of range in {source}: sheet numbers start at 1, the first tab. {List(names)}"),
        };
        return workbook.TryOpenWorksheet(sheet)
            ? new NamedColumns(workbook, Names(workbook, options.HasHeader, $"sheet '{sheet}' of {source}"), $"sheet '{sheet}' of {source}")
            : throw new InvalidOperationException($"Sheet '{sheet}' of {source} could not be opened.");
    }

    // Returns what wrap builds around a reader this class just created; if wrap fails, the reader is disposed so a
    // rejected file is not left open.
    private static NamedColumns Owned(IDisposable created, Func<NamedColumns> wrap)
    {
        try
        {
            return wrap();
        }
        catch
        {
#pragma warning disable IDISP007 // The caller created this reader and passes ownership; nothing else holds it.
            created.Dispose();
#pragma warning restore IDISP007
            throw;
        }
    }

    private static string List(string[] names) =>
        names.Length == 0
            ? "The workbook has no sheets."
            : $"The workbook has {names.Length.ToString(CultureInfo.InvariantCulture)} sheet(s): {string.Join(", ", names.Select((name, index) => $"{(index + 1).ToString(CultureInfo.InvariantCulture)} '{name}'"))}.";

    // A header row must name every column once: an empty or repeated name cannot be a column a profile reads by name.
    // Without a header, columns are Column1 to ColumnN, so profiles map them by position.
    private static string[] Names(IDataReader reader, bool hasHeader, string source)
    {
        if (!hasHeader)
            return [.. Enumerable.Range(1, reader.FieldCount).Select(position => "Column" + position.ToString(CultureInfo.InvariantCulture))];
        if (reader.FieldCount == 0)
            throw new InvalidDataException($"The header row of {source} is empty. With a header, row 1 must name the columns, starting at cell A1.");
        var names = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
        var empty = names.Select((name, index) => (name, index)).Where(pair => string.IsNullOrWhiteSpace(pair.name)).Select(pair => (pair.index + 1).ToString(CultureInfo.InvariantCulture)).ToArray();
        var repeated = names.Where(name => !string.IsNullOrWhiteSpace(name)).GroupBy(name => name, StringComparer.Ordinal).Where(group => group.Skip(1).Any()).Select(group => $"'{group.Key}'").ToArray();
        string[] problems =
        [
            .. empty.Length > 0 ? [$"column(s) {string.Join(", ", empty)} have no name"] : Array.Empty<string>(),
            .. repeated.Length > 0 ? [$"{string.Join(", ", repeated)} appear more than once"] : Array.Empty<string>(),
        ];
        return problems.Length == 0
            ? names
            : throw new InvalidDataException($"The header row of {source} cannot name the columns: {string.Join("; ", problems)}.");
    }
}
