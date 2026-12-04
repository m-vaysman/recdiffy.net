using System.Data;
using System.Globalization;
using Sylvan.Data.Csv;
using Sylvan.Data.Excel;

namespace RecDiffy.IO;

#pragma warning disable IDISP001
// Gives the engine the column names this adapter settled on and passes everything else through to the reader it owns.
internal sealed class NamedColumns(IDataReader inner, string[] names, string? location = null) : IDataReader
{
    public object this[int i] => GetValue(i);

    public object this[string name] => GetValue(GetOrdinal(name));

    public int Depth => inner.Depth;

    public bool IsClosed => inner.IsClosed;

    public int RecordsAffected => inner.RecordsAffected;

    public int FieldCount => inner.FieldCount;

    public string GetName(int i) => i >= 0 && i < names.Length
        ? names[i]
        : throw new ArgumentOutOfRangeException(nameof(i), i, "Column ordinal is out of range.");

    public int GetOrdinal(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var ordinal = Array.FindIndex(names, candidate => string.Equals(candidate, name, StringComparison.Ordinal));
        return ordinal >= 0 ? ordinal : throw new ArgumentException($"No column is named '{name}'.", nameof(name));
    }

    public bool Read() => inner.Read();

    public bool NextResult() => inner.NextResult();

    public void Close() => inner.Close();

#pragma warning disable IDISP007 // This wrapper owns the reader it wraps: TabularReaders creates both and returns only the wrapper.
    public void Dispose() => inner.Dispose();
#pragma warning restore IDISP007

    public DataTable? GetSchemaTable() => inner.GetSchemaTable();

    public bool GetBoolean(int i) => inner.GetBoolean(i);

    public byte GetByte(int i) => inner.GetByte(i);

    public long GetBytes(int i, long fieldOffset, byte[]? buffer, int bufferoffset, int length) => inner.GetBytes(i, fieldOffset, buffer, bufferoffset, length);

    public char GetChar(int i) => inner.GetChar(i);

    public long GetChars(int i, long fieldoffset, char[]? buffer, int bufferoffset, int length) => inner.GetChars(i, fieldoffset, buffer, bufferoffset, length);

    public IDataReader GetData(int i) => inner.GetData(i);

    public string GetDataTypeName(int i) => inner.GetDataTypeName(i);

    public DateTime GetDateTime(int i) => inner.GetDateTime(i);

    public decimal GetDecimal(int i) => inner.GetDecimal(i);

    public double GetDouble(int i) => inner.GetDouble(i);

    public Type GetFieldType(int i) => inner.GetFieldType(i);

    public float GetFloat(int i) => inner.GetFloat(i);

    public Guid GetGuid(int i) => inner.GetGuid(i);

    public short GetInt16(int i) => inner.GetInt16(i);

    public int GetInt32(int i) => inner.GetInt32(i);

    public long GetInt64(int i) => inner.GetInt64(i);

    public string GetString(int i) => inner.GetString(i);

    // The engine never interprets a double (#158). A workbook number reaches it as the decimal the workbook stores.
    // Sylvan narrows whole numbers to Int32, or to Int64 by the double's binary value: from 2^53 up that is not the stored
    // text (18014398509484530 arrives as ...528), so an Int64 goes back through the double's shortest text (#169).
    // A number no decimal holds exactly stays a double, and decimal.parse reports it.
    public object GetValue(int i) => Value(i) switch
    {
        int number => (decimal)number,
        long number when WorkbookNumbers.Exact(number) is { } exact => exact,
        double number when WorkbookNumbers.Exact(number) is { } exact => exact,
        var value => value,
    };

    // A workbook error cell breaks the input contract, so the file is rejected with the cell named (spec v3 §1.2, §3.4; #169).
    private object Value(int i)
    {
        try
        {
            return inner.GetValue(i);
        }
        catch (ExcelFormulaException error)
        {
            throw WorkbookErrors.Rejection(location ?? "the workbook", error);
        }
    }

    public int GetValues(object[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var count = Math.Min(values.Length, FieldCount);
        for (var ordinal = 0; ordinal < count; ordinal++)
            values[ordinal] = GetValue(ordinal);
        return count;
    }

    public bool IsDBNull(int i) => inner.IsDBNull(i);
}
