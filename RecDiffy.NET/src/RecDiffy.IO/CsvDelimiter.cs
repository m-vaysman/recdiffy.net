using System.Text;

namespace RecDiffy.IO;

/// <summary>A field delimiter: one character, or automatic detection when the caller chooses it.</summary>
public sealed record CsvDelimiter
{
    private CsvDelimiter(char? character) => Character = character;

    public static CsvDelimiter Comma { get; } = new(',');

    public static CsvDelimiter Tab { get; } = new('\t');

    public static CsvDelimiter Pipe { get; } = new('|');

    public static CsvDelimiter Semicolon { get; } = new(';');

    /// <summary>Lets the CSV reader detect the delimiter from the header row. Only used when chosen; it is never a default.</summary>
    public static CsvDelimiter DetectAutomatically { get; } = new((char?)null);

    /// <summary>The character, or null when the delimiter is detected.</summary>
    public char? Character { get; }

    public static CsvDelimiter Of(char character) => character switch
    {
        '\r' or '\n' => throw new ArgumentException("A line break cannot be a field delimiter.", nameof(character)),
        _ => new(character),
    };
}
