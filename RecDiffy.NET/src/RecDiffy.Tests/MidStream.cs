using System.Globalization;
using System.Runtime.CompilerServices;

namespace RecDiffy.Tests;

// A one-key profile and row sources that fail, or cancel the run, after they have yielded rows.
internal static class MidStream
{
    public static readonly SourceMap<(string Id, string Qty)> Map = new SourceMap<(string Id, string Qty)>()
        .Text("Id", row => row.Id)
        .Text("Qty", row => row.Qty);

    public static RecordSource Source(string side, IAsyncEnumerable<(string Id, string Qty)> rows) =>
        RecordSources.FromObjects(side, rows, Map);

    public static CompiledProfile Profile() =>
        CultureProfile.Compile(
            """
            {
              "formatVersion": 1,
              "profileId": "async-mid-stream",
              "version": "1.0.0",
              "culture": "en-US",
              "sources": { "left": { "rowKey": "Id" }, "right": { "rowKey": "Id" } },
              "fields": [
                { "name": "Id", "type": "Identifier", "role": "Key" },
                { "name": "Quantity", "type": "Decimal", "scale": 2, "role": "Economic" }
              ],
              "normalization": {
                "left": {
                  "identify": [ { "rule": "identifier.map", "from": "Id", "to": "Id", "scheme": "Id" } ],
                  "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" } ]
                },
                "right": {
                  "identify": [ { "rule": "identifier.map", "from": "Id", "to": "Id", "scheme": "Id" } ],
                  "parse": [ { "rule": "decimal.parse", "from": "Qty", "to": "Quantity" } ]
                }
              },
              "paths": [ { "id": "all", "route": { "rule": "route.all" }, "passes": [ { "id": "P1", "pass": "match.naturalKey", "key": [ "Id" ] } ] } ]
            }
            """,
            CultureInfo.InvariantCulture);

    public static async IAsyncEnumerable<(string Id, string Qty)> Rows(string prefix, int count)
    {
        foreach (var index in Enumerable.Range(1, count))
        {
            await Task.Yield();
            yield return ($"{prefix}{index}", "1");
        }
    }

    public static async IAsyncEnumerable<(string Id, string Qty)> ThrowsAfterFirst(string prefix, Exception failure)
    {
        await Task.Yield();
        yield return ($"{prefix}1", "1");
        await Task.Yield();
        throw failure;
    }

    // A well-behaved source: it takes the token the run hands it and stops when it is cancelled.
    public static async IAsyncEnumerable<(string Id, string Qty)> CancelsAfterFirst(
        CancellationTokenSource source,
        Seen seen,
        [EnumeratorCancellation] CancellationToken token = default)
    {
        await Task.Yield();
        yield return ("L1", "1");
        source.Cancel();
        seen.Cancelled = token.IsCancellationRequested;
        token.ThrowIfCancellationRequested();
        yield return ("L2", "1");
    }

    // Cancels the run while it hands out row 2, then keeps yielding without looking at any token.
    public static IEnumerable<(string Id, string Qty)> CancelsThenKeepsYielding(CancellationTokenSource source, Pulled pulled)
    {
        foreach (var index in Enumerable.Range(1, 1_000))
        {
            pulled.Count++;
            if (index is 2)
                source.Cancel();
            yield return ($"L{index}", "1");
        }
    }

    public static async IAsyncEnumerable<(string Id, string Qty)> CancelsThenKeepsYieldingAsync(CancellationTokenSource source, Pulled pulled)
    {
        foreach (var row in CancelsThenKeepsYielding(source, pulled))
        {
            await Task.Yield();
            yield return row;
        }
    }

    public sealed class Seen
    {
        public bool Cancelled { get; set; }
    }

    public sealed class Pulled
    {
        public int Count { get; set; }
    }
}
