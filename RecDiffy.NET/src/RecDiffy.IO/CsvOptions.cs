using System.Text;

namespace RecDiffy.IO;

/// <summary>How to read a delimited text file. <see cref="HasHeader"/> and <see cref="Delimiter"/> must be stated; nothing is detected unless asked for.</summary>
public sealed record CsvOptions
{
    /// <summary>True: the first row holds column names and every later row is data. False: columns are named <c>Column1</c> to <c>ColumnN</c> and every row is data.</summary>
    public required bool HasHeader { get; init; }

    public required CsvDelimiter Delimiter { get; init; }

    public char Quote { get; init; } = '"';

    /// <summary>The character that escapes a quote inside a quoted field. The default doubles the quote, as RFC 4180 does.</summary>
    public char Escape { get; init; } = '"';

    /// <summary>
    /// The file's text encoding; UTF-8 unless stated. A byte-order mark for this encoding is skipped; no other encoding is
    /// detected. Bytes that are invalid in this encoding fail the read rather than being replaced.
    /// </summary>
    public Encoding Encoding { get; init; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);
}
