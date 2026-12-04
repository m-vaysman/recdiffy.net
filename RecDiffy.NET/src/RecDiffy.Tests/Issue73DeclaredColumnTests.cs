using System.Data;
using System.Globalization;
using RecDiffy.RulePacks.Trading;
using static RecDiffy.Tests.SemanticsGroupAHarness;

namespace RecDiffy.Tests;

// Issue 73, stabilization. A column that sources.<side>.columns declares must be in the input, whatever kind of source supplies
// it. A data reader has always refused an input without it. In a profile of format version 2 an in-memory source is refused
// the same way, with the same code and the same message. Version 1 reads an in-memory source as before. Every profile declares
// a culture.
public class Issue73DeclaredColumnTests
{
    private sealed record Item(string Id, string Ref, decimal? Amt);

    private static readonly string[] Columns = ["Id", "Ref", "Amt"];

    private static readonly string[] Fields = [KeyField, Field("Amount", "Decimal", "Economic", 2)];

    private static string Profile(int version) =>
        Issue73ReadContractTests.Profile(version, Columns, Fields, Issue73ReadContractTests.SideText([KeyRule], [Number("Amt", "Amount")], [], []));

    private static CompiledProfile Compiled(int version) =>
        Reconciler.Compile(ProfileDocument.Parse(Profile(version)), TradingRulePack.AddTo(RuleRegistry.CreateCore()));

    private static SourceMap<Item> Full() =>
        new SourceMap<Item>().Text("Id", item => item.Id).Text("Ref", item => item.Ref).Decimal("Amt", item => item.Amt);

    private static SourceMap<Item> WithoutAmount() =>
        new SourceMap<Item>().Text("Id", item => item.Id).Text("Ref", item => item.Ref);

    private static readonly Item[] Items = [new("1", "T1", 10m)];

    private static RecordSource Objects(string side, SourceMap<Item> map, Item[]? rows = null) =>
        RecordSources.FromObjects(side, rows ?? Items, map);

    private static async IAsyncEnumerable<Item> Stream(Item[] rows)
    {
        foreach (var row in rows)
            yield return row;
        await Task.CompletedTask.ConfigureAwait(false);
    }

    private static RecordSource Streamed(string side, SourceMap<Item> map) =>
        RecordSources.FromObjects(side, Stream(Items), map);

    private static IReconciliationResult Run(CompiledProfile profile, RecordSource left, RecordSource right) =>
        Reconciler.Run(profile, left, right, ReferenceDataSet.Empty);

    [Fact]
    public void Version_two_refuses_an_in_memory_left_source_that_lacks_a_declared_column()
    {
        var thrown = Assert.Throws<SourceInputException>(() => Run(Compiled(2), Objects("left", WithoutAmount()), Objects("right", Full())));

        var error = Assert.Single(thrown.Errors);
        Assert.Equal("MissingColumn", error.Code);
        Assert.Equal("The left input lacks column 'Amt', which sources.left.columns declares.", error.Message);
    }

    [Fact]
    public void Version_two_refuses_an_in_memory_right_source_that_lacks_a_declared_column()
    {
        var thrown = Assert.Throws<SourceInputException>(() => Run(Compiled(2), Objects("left", Full()), Objects("right", WithoutAmount())));

        Assert.Equal("The right input lacks column 'Amt', which sources.right.columns declares.", Assert.Single(thrown.Errors).Message);
    }

    [Fact]
    public void Version_two_reports_the_missing_column_of_each_side_in_one_refusal()
    {
        var thrown = Assert.Throws<SourceInputException>(() => Run(Compiled(2), Objects("left", WithoutAmount()), Objects("right", WithoutAmount())));

        Assert.Equal(["left", "right"], thrown.Errors.Select(error => error.Message.Split(' ')[1]).ToArray());
    }

    [Fact]
    public async Task The_asynchronous_run_refuses_it_too()
    {
        var thrown = await Assert.ThrowsAsync<SourceInputException>(() => Reconciler.RunAsync(Compiled(2), Objects("left", WithoutAmount()), Objects("right", Full()), ReferenceDataSet.Empty)).ConfigureAwait(true);

        Assert.Equal("MissingColumn", Assert.Single(thrown.Errors).Code);
    }

    [Fact]
    public void A_source_of_an_asynchronous_stream_is_refused_too()
    {
        var thrown = Assert.Throws<SourceInputException>(() => Run(Compiled(2), Streamed("left", Full()), Streamed("right", WithoutAmount())));

        Assert.Equal("The right input lacks column 'Amt', which sources.right.columns declares.", Assert.Single(thrown.Errors).Message);
    }

    [Fact]
    public void Version_two_runs_an_in_memory_source_that_has_every_declared_column()
    {
        var result = Run(Compiled(2), Objects("left", Full()), Objects("right", Full()));

        Assert.Equal(1, result.Summary.Matched);
    }

    [Fact]
    public void A_declared_column_whose_cells_are_all_empty_is_still_present()
    {
        Item[] blank = [new("1", "T1", null)];

        var result = Run(Compiled(2), Objects("left", Full(), blank), Objects("right", Full(), blank));

        Assert.Equal(1, result.Summary.Matched);
    }

    [Fact]
    public void Version_one_reads_an_in_memory_source_without_the_column_as_it_always_did()
    {
        var result = Run(Compiled(1), Objects("left", WithoutAmount()), Objects("right", Full()));

        Assert.Equal(1, result.Summary.Matched);
    }

    [Fact]
    public void A_source_with_no_rows_has_no_columns_to_check()
    {
        var result = Run(Compiled(2), Objects("left", WithoutAmount(), []), Objects("right", Full(), []));

        Assert.Equal(0, result.Summary.Matched);
    }

    [Fact]
    public void A_data_reader_without_the_column_gives_the_same_code_and_message_as_an_in_memory_source()
    {
        using var table = new DataTable { Locale = CultureInfo.InvariantCulture };
#pragma warning disable IDISP004 // The table owns the columns it adds.
        table.Columns.Add("Id", typeof(string));
        table.Columns.Add("Ref", typeof(string));
#pragma warning restore IDISP004
        table.Rows.Add("1", "T1");

        var fromReader = Assert.Throws<SourceInputException>(() => Run(Compiled(2), RecordSources.FromDataReader("left", table.CreateDataReader, new TabularOptions()), Objects("right", Full())));
        var fromObjects = Assert.Throws<SourceInputException>(() => Run(Compiled(2), Objects("left", WithoutAmount()), Objects("right", Full())));

        Assert.Equal(fromReader.Errors, fromObjects.Errors);
    }

    [Fact]
    public void A_data_reader_without_the_column_is_still_refused_in_version_one()
    {
        using var table = new DataTable { Locale = CultureInfo.InvariantCulture };
#pragma warning disable IDISP004 // The table owns the columns it adds.
        table.Columns.Add("Id", typeof(string));
        table.Columns.Add("Ref", typeof(string));
#pragma warning restore IDISP004
        table.Rows.Add("1", "T1");

        var thrown = Assert.Throws<SourceInputException>(() => Run(Compiled(1), RecordSources.FromDataReader("left", table.CreateDataReader, new TabularOptions()), Objects("right", Full())));

        Assert.Equal("MissingColumn", Assert.Single(thrown.Errors).Code);
    }
}
