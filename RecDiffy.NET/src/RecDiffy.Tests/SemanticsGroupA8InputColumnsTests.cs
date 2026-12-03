using System.Data;

namespace RecDiffy.Tests;

// A side that declares sources.<side>.columns is refused an input that lacks one, before the first data row is read. Only a
// reader that exposes its headers is checked. An object source has no header, so it is read as before.
public class SemanticsGroupA8InputColumnsTests
{
    private const string Declared = """
        {
          "formatVersion": 1,
          "profileId": "input-columns",
          "version": "1.0.0",
          "culture": "",
          "sources": {
            "left": { "columns": ["Ref", "Amt", "Asset"] },
            "right": { }
          },
          "fields": [
            { "name": "TradeId", "type": "Symbol", "role": "Key" },
            { "name": "Amount", "type": "Decimal", "scale": 2, "role": "Economic" }
          ],
          "normalization": {
            "left": {
              "identify": [ { "rule": "symbol.map", "from": "Ref", "to": "TradeId" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Amt", "to": "Amount" } ]
            },
            "right": {
              "identify": [ { "rule": "symbol.map", "from": "Ref", "to": "TradeId" } ],
              "parse": [ { "rule": "decimal.parse", "from": "Amt", "to": "Amount" } ]
            }
          },
          "paths": [ {
            "id": "p", "route": { "rule": "route.all" },
            "passes": [ { "id": "K", "pass": "match.naturalKey", "key": ["TradeId"] } ]
          } ]
        }
        """;

    private const string DeclaredList = "\"columns\": [\"Ref\", \"Amt\", \"Asset\"]";

    private static CompiledProfile Compile(string json) =>
        Reconciler.Compile(ProfileDocument.Parse(json), RuleRegistry.CreateCore());

    private static string WithLeftColumns(string list) =>
        Declared.Replace(DeclaredList, list, StringComparison.Ordinal);

    private static CountingReader Reader(string[] names, params string[][] rows) => new(names, rows);

    private static IReconciliationResult Run(CompiledProfile profile, RecordSource left, RecordSource? right = null) =>
        Reconciler.Run(profile, left, right ?? RecordSources.FromDataReader("right", () => Reader(["Ref", "Amt"], ["T1", "1"]), new TabularOptions()), ReferenceDataSet.Empty);

    [Fact]
    public void A_reader_missing_a_declared_column_is_refused_before_any_row_is_read()
    {
        var reader = Reader(["Ref", "Amt"], ["T1", "1"]);

        var failure = Assert.Throws<SourceInputException>(() =>
            Run(Compile(Declared), RecordSources.FromDataReader("left", () => reader, new TabularOptions())));

        Assert.Equal(
            new InputError("MissingColumn", "The left input lacks column 'Asset', which sources.left.columns declares."),
            Assert.Single(failure.Errors));
        Assert.Equal(0, reader.Reads);
        Assert.Equal("MissingColumn: The left input lacks column 'Asset', which sources.left.columns declares.", failure.Message);
    }

    [Fact]
    public void Two_missing_columns_give_two_errors_in_declared_order()
    {
        var profile = Compile(WithLeftColumns("\"columns\": [\"Ref\", \"Zed\", \"Amt\", \"Asset\"]"));

        var failure = Assert.Throws<SourceInputException>(() =>
            Run(profile, RecordSources.FromDataReader("left", () => Reader(["Ref", "Amt"], ["T1", "1"]), new TabularOptions())));

        Assert.Equal(["Zed", "Asset"], failure.Errors.Select(error => error.Message.Split("'")[1]), StringComparer.Ordinal);
        Assert.All(failure.Errors, error => Assert.Equal("MissingColumn", error.Code));
    }

    [Fact]
    public async Task The_async_run_refuses_the_same_input()
    {
        var failure = await Assert.ThrowsAsync<SourceInputException>(() => Reconciler.RunAsync(
            Compile(Declared),
            RecordSources.FromDataReader("left", () => Reader(["Ref", "Amt"], ["T1", "1"]), new TabularOptions()),
            RecordSources.FromDataReader("right", () => Reader(["Ref", "Amt"], ["T1", "1"]), new TabularOptions()),
            ReferenceDataSet.Empty));

        Assert.Single(failure.Errors);
    }

    [Fact]
    public void Extra_unlisted_columns_are_accepted()
    {
        var result = Run(
            Compile(Declared),
            RecordSources.FromDataReader("left", () => Reader(["Ref", "Amt", "Asset", "Extra"], ["T1", "1", "Bond", "x"]), new TabularOptions()));

        Assert.Equal(1, result.Summary.Exact);
    }

    [Fact]
    public void Without_a_columns_member_a_missing_column_is_read_as_it_is_today()
    {
        var profile = Compile(Declared.Replace("\"left\": { " + DeclaredList + " }", "\"left\": { }", StringComparison.Ordinal));

        var result = Run(profile, RecordSources.FromDataReader("left", () => Reader(["Ref", "Amt"], ["T1", "1"]), new TabularOptions()));

        Assert.Equal(1, result.Summary.Exact);
    }

    [Fact]
    public void An_empty_reader_that_exposes_its_headers_is_checked_and_one_that_exposes_none_is_not()
    {
        var profile = Compile(Declared);

        Assert.Throws<SourceInputException>(() => Run(profile, RecordSources.FromDataReader("left", () => Reader(["Ref", "Amt"]), new TabularOptions())));

        var silent = Run(profile, RecordSources.FromDataReader("left", () => Reader(["", ""]), new TabularOptions()), RecordSources.FromDataReader("right", () => Reader(["", ""]), new TabularOptions()));
        Assert.Equal(0, silent.Summary.Exact);
    }

    [Fact]
    public void An_object_source_has_no_header_and_is_not_checked()
    {
        var map = new SourceMap<(string Ref, decimal Amt)>().Text("Ref", row => row.Ref).Decimal("Amt", row => row.Amt);

        var result = Run(Compile(Declared), RecordSources.FromObjects("left", [("T1", 1m)], map));

        Assert.Equal(1, result.Summary.Exact);
    }

    [Fact]
    public void The_hash_changes_with_the_list_and_not_without_it()
    {
        var without = Declared.Replace("\"left\": { " + DeclaredList + " }", "\"left\": { }", StringComparison.Ordinal);
        var empty = WithLeftColumns("\"columns\": [\"Ref\", \"Amt\"]");
        var reordered = WithLeftColumns("\"columns\": [\"Amt\", \"Ref\"]");
        string[] hashes = [.. new[] { Declared, without, empty, reordered }.Select(json => Compile(json).Hash)];

        Assert.Equal(4, hashes.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(Compile(without).Hash, Compile(without).Hash);
        Assert.Equal(Compile(Declared).Hash, Compile(ProfileDocument.Parse(Declared).ToJson()).Hash);
    }

    [Fact]
    public void The_pre_flight_check_reports_the_same_missing_columns()
    {
        var missing = ProfileCheck.AgainstHeaders(ProfileDocument.Parse(Declared), ["Ref", "Amt"], ["Ref", "Amt"]);

        var column = Assert.Single(missing);
        Assert.Equal("Asset", column.Column);
        Assert.Equal("sources.left.columns[2]", column.Location);
    }

    private sealed class CountingReader(string[] names, string[][] rows) : IDataReader
    {
        private int _row = -1;

        public int Reads { get; private set; }

        public int FieldCount => names.Length;

        public object this[int i] => GetValue(i);

        public object this[string name] => GetValue(GetOrdinal(name));

        public int Depth => 0;

        public bool IsClosed => false;

        public int RecordsAffected => -1;

        public string GetName(int i) => names[i];

        public object GetValue(int i) => rows[_row][i];

        public bool Read()
        {
            Reads++;
            return ++_row < rows.Length;
        }

        public bool IsDBNull(int i) => false;

        public int GetOrdinal(string name) => Array.IndexOf(names, name);

        public void Dispose()
        {
        }

        public void Close()
        {
        }

        public bool NextResult() => false;

        public DataTable GetSchemaTable() => throw new NotSupportedException();

        public bool GetBoolean(int i) => throw new NotSupportedException();

        public byte GetByte(int i) => throw new NotSupportedException();

        public long GetBytes(int i, long fieldOffset, byte[]? buffer, int bufferoffset, int length) => throw new NotSupportedException();

        public char GetChar(int i) => throw new NotSupportedException();

        public long GetChars(int i, long fieldoffset, char[]? buffer, int bufferoffset, int length) => throw new NotSupportedException();

        public IDataReader GetData(int i) => throw new NotSupportedException();

        public string GetDataTypeName(int i) => "string";

        public DateTime GetDateTime(int i) => throw new NotSupportedException();

        public decimal GetDecimal(int i) => throw new NotSupportedException();

        public double GetDouble(int i) => throw new NotSupportedException();

        public Type GetFieldType(int i) => typeof(string);

        public float GetFloat(int i) => throw new NotSupportedException();

        public Guid GetGuid(int i) => throw new NotSupportedException();

        public short GetInt16(int i) => throw new NotSupportedException();

        public int GetInt32(int i) => throw new NotSupportedException();

        public long GetInt64(int i) => throw new NotSupportedException();

        public string GetString(int i) => rows[_row][i];

        public int GetValues(object[] values) => throw new NotSupportedException();
    }
}
