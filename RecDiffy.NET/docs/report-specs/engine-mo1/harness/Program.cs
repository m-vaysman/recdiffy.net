// Runs the RecDiffy engine (built from origin/main) on the fixture-v1 workbook with the profile and
// reference data from RecDiffy.Tests/WorkbookAcceptanceTests.cs, copied verbatim, then writes the
// engine's own result and side-by-side view to JSON. No reconciliation logic lives here.
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using RecDiffy;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;

var book = args[0];
var output = args[1];
var commit = args.Length > 2 ? args[2] : "";

var left = XlsxSheet.Read(book, 1);
var right = XlsxSheet.Read(book, 2);
var expected = XlsxSheet.Read(book, 3);
var profile = Reconciler.Compile(ProfileDocument.Parse(V1.Profile), TradingRulePack.AddTo(RuleRegistry.CreateCore()));
var result = Reconciler.Run(profile, V1.Rows("left", left), V1.Rows("right", right), V1.Reference());
var byKey = result.Rows.ToDictionary(row => row.Row.RowKey, StringComparer.Ordinal);

// The acceptance test's checks, counted instead of asserted (xunit cannot be restored offline).
var checks = new List<object>();
var passed = 0;
foreach (var row in expected)
{
    var outcome = row.GetValueOrDefault("ExpectedOutcome")?.ToString();
    var internalIds = V1.Ids(row.GetValueOrDefault("InternalRowIDs"));
    var counterpartyIds = V1.Ids(row.GetValueOrDefault("CounterpartyRowIDs"));
    string? failure = outcome switch
    {
        "EXACT" or "NORMALIZED" => Matched(internalIds, counterpartyIds, FieldOutcome.Exact),
        "FIELD_BREAK" => Matched(internalIds, counterpartyIds, FieldOutcome.Break),
        "INTERNAL_ONLY" => internalIds.All(id => byKey[id].Disposition == Disposition.LeftOnly) ? null : "not LeftOnly",
        "COUNTERPARTY_ONLY" => counterpartyIds.All(id => byKey[id].Disposition == Disposition.RightOnly) ? null : "not RightOnly",
        "AMBIGUOUS" => internalIds.Concat(counterpartyIds).All(id => byKey[id].Disposition == Disposition.Ambiguous) ? null : "not Ambiguous",
        _ => null,
    };
    if (failure is null) passed++;
    else checks.Add(new { caseId = row.GetValueOrDefault("CaseID")?.ToString(), outcome, failure });
}

string? Matched(string[] l, string[] r, FieldOutcome want)
{
    var entry = result.Entries.SingleOrDefault(item => item.Left.Any(member => member.RowKey == l[0]));
    if (entry is null) return "no entry";
    if (entry.Alignment != Alignment.Matched) return $"alignment {entry.Alignment}";
    if (entry.Outcome != want) return $"outcome {entry.Outcome}";
    if (!l.Order(StringComparer.Ordinal).SequenceEqual(entry.Left.Select(m => m.RowKey).Order(StringComparer.Ordinal))) return "left members differ";
    if (!r.Order(StringComparer.Ordinal).SequenceEqual(entry.Right.Select(m => m.RowKey).Order(StringComparer.Ordinal))) return "right members differ";
    return l.Concat(r).All(id => byKey[id].Disposition == Disposition.Matched) ? null : "row not Matched";
}

// The engine's own side-by-side view, one block per currency so amounts are never added across currencies.
var currencies = result.Rows.Where(row => row.Disposition is not Disposition.Suppressed)
    .Select(row => result.Canonical(row.Row).Text("Currency")).Where(c => c.Length > 0).Distinct().Order(StringComparer.Ordinal).ToArray();
var sideBySide = currencies.Select(ccy => new
{
    currency = ccy,
    spec = new { rows = new[] { "Counterparty" }, columns = new[] { "Asset" }, measures = new[] { "Quantity" }, filter = $"Currency = {ccy}" },
    lines = result.BuildSideBySide(new SideBySideSpec(["Counterparty"], ["Asset"], [new MeasureSpec("Quantity")], new FilterSpec("Currency", ccy)))
        .Lines.Select(line => new
        {
            row = line.Row,
            column = line.Column,
            cells = line.Cells.ToDictionary(cell => cell.Key, cell => new
            {
                left = cell.Value.Left, right = cell.Value.Right, delta = cell.Value.Delta,
                leftOnly = cell.Value.LeftOnly, rightOnly = cell.Value.RightOnly, matchedDelta = cell.Value.MatchedDelta,
            }),
        }),
}).ToArray();

var json = new
{
    meta = new
    {
        producedBy = "RecDiffy engine, Reconciler.Run + ReconciliationResult.BuildSideBySide",
        sourceCommit = commit,
        engineVersion = result.Run.EngineVersion,
        profileHash = result.Run.ProfileHash,
        referenceId = result.Run.ReferenceId,
        workbook = Path.GetFileName(book),
        leftRows = left.Count,
        rightRows = right.Count,
    },
    summary = result.Summary,
    acceptance = new { cases = expected.Count, passed, failures = checks },
    sideBySide,
    rows = result.Rows.Select(row => new
    {
        source = row.Row.Source,
        rowKey = row.Row.RowKey,
        disposition = row.Disposition.ToString(),
        entryId = row.EntryId?.Value,
        counterparty = result.Canonical(row.Row).Text("Counterparty"),
        asset = result.Canonical(row.Row).Text("Asset"),
        currency = result.Canonical(row.Row).Text("Currency"),
        quantity = result.Canonical(row.Row).IsNull("Quantity") ? (decimal?)null : result.Canonical(row.Row)["Quantity"].Number,
        diagnostics = row.Diagnostics.Select(d => d.ToString()),
    }),
    entries = result.Entries.Select(entry => new
    {
        id = entry.Id.Value,
        path = entry.PathId,
        alignment = entry.Alignment.ToString(),
        composition = entry.Composition.ToString(),
        outcome = entry.Outcome.ToString(),
        committedBy = entry.Explanation.CommittedBy,
        left = entry.Left.Select(m => m.RowKey),
        right = entry.Right.Select(m => m.RowKey),
        diffs = entry.Diffs.Where(d => d.Outcome is not FieldOutcome.Exact and not FieldOutcome.NotCompared).Select(d => new
        {
            field = d.Field.Name,
            outcome = d.Outcome.ToString(),
            left = result.Format(d.Left),
            right = result.Format(d.Right),
            delta = d.Delta.Kind switch { DeltaKind.Number => d.Delta.Number.ToString(CultureInfo.InvariantCulture), DeltaKind.Days => d.Delta.Days.ToString(CultureInfo.InvariantCulture), _ => "" },
        }),
        trail = entry.Explanation.Trail.Select(t => new { pass = t.PassId, verdict = t.Verdict.ToString(), detail = t.Detail }),
    }),
};
File.WriteAllText(output, JsonSerializer.Serialize(json, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"profile {result.Run.ProfileHash[..12]} engine {result.Run.EngineVersion}");
Console.WriteLine($"summary {result.Summary}");
Console.WriteLine($"acceptance {passed}/{expected.Count} cases pass; {checks.Count} fail");
Console.WriteLine($"currencies {string.Join(",", currencies)}");
