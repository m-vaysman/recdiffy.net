using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;

namespace RecDiffy.Tests;

internal static class GoldenResult
{
    // A name no profile declares and no source has, to pin what the engine returns for one.
    private const string Unknown = "NotDeclared";

    public static IReconciliationResult Run(GoldenScenario scenario, IReadOnlyList<int>? left = null, IReadOnlyList<int>? right = null, RunOptions? options = null) =>
        scenario.Left.Run(left, leftSource => scenario.Right.Run(right, rightSource => Reconciler.Run(scenario.Compile(), leftSource, rightSource, scenario.Reference, options)));

    // left and right say which fixed row each input position holds, so a row reads the same wherever it was fed in.
    // anyOrder puts the three orders that follow the input into a fixed order; it changes nothing else.
    public static string Text(GoldenScenario scenario, IReconciliationResult result, bool anyOrder = false, IReadOnlyList<int>? left = null, IReadOnlyList<int>? right = null) =>
        string.Join('\n', new Writer(scenario, result, anyOrder, left, right).Lines());

    private sealed class Writer(GoldenScenario scenario, IReconciliationResult result, bool anyOrder, IReadOnlyList<int>? left, IReadOnlyList<int>? right)
    {
        private readonly string[] _fields = [.. scenario.Compile().Document.Fields.Select(field => field.Name), Unknown];

        public IEnumerable<string> Lines() =>
        [
            $"# What the engine returns for the fixed {scenario.Name} inputs of GoldenResultsTests, in the order the engine returns it:",
            "# every entry, member, diff, explanation, row, diagnostic, raw cell, canonical value and trace step, the summary,",
            "# and the side-by-side views. A value is written with every part it has, and with what Format and Text() make of it.",
            "# Not here: the engine version, which changes with every build, and the interned ids inside a canonical value.",
            "# GoldenResultsTests compares the engine with this file on net8.0 and net10.0, and fails on any difference.",
            "# To accept an intended change, copy the .actual.txt file the failing test names over this file and commit it.",
            "",
            "[run]",
            $"profileHash={result.Run.ProfileHash}",
            $"reference={result.Run.ReferenceId} hash={Quote(result.Run.ReferenceHash)}",
            .. result.Run.Reading.OrderBy(side => side.Key, StringComparer.Ordinal).Select(side =>
                $"reading {side.Key}: culture={Quote(side.Value.Culture)} decimal={Quote(side.Value.DecimalSeparator)} group={Quote(side.Value.GroupSeparator)} origin={side.Value.Origin.ToInvariant()} strictDateFormats={Flag(side.Value.StrictDateFormats)}"),
            "",
            "[summary]",
            $"Matched={result.Summary.Matched.ToInvariant()} Exact={result.Summary.Exact.ToInvariant()} WithinTolerance={result.Summary.WithinTolerance.ToInvariant()} Break={result.Summary.Break.ToInvariant()}",
            $"LeftOnly={result.Summary.LeftOnly.ToInvariant()} RightOnly={result.Summary.RightOnly.ToInvariant()} Ambiguous={result.Summary.Ambiguous.ToInvariant()} SearchIncomplete={result.Summary.SearchIncomplete.ToInvariant()}",
            $"Quarantined={result.Summary.Quarantined.ToInvariant()} Suppressed={result.Summary.Suppressed.ToInvariant()}",
            $"entries={result.Entries.Length.ToInvariant()} rows={result.Rows.Length.ToInvariant()}",
            "",
            "[entries]",
            .. Entries().SelectMany(Entry),
            "[rows]",
            .. Rows().SelectMany(Row),
            .. scenario.Views.SelectMany(View),
        ];

        // Unmatched entries of one alignment on one route come in input order, so anyOrder sorts each such run.
        private IEnumerable<ResultEntry> Entries() =>
            anyOrder ? Sorted(result.Entries, SameUnmatchedKind) : result.Entries;

        private IEnumerable<ResultEntry> Sorted(IEnumerable<ResultEntry> entries, Func<ResultEntry, ResultEntry, bool> together) =>
            Runs(entries, together).SelectMany(run => run.OrderBy(entry => Refs(Sorted(entry.Left.Concat(entry.Right))), StringComparer.Ordinal));

        private static IEnumerable<IReadOnlyList<ResultEntry>> Runs(IEnumerable<ResultEntry> entries, Func<ResultEntry, ResultEntry, bool> together)
        {
            var run = new List<ResultEntry>();
            foreach (var entry in entries)
            {
                if (run is [.., var last] && together(last, entry) is false)
                {
                    yield return run;
                    run = [];
                }

                run.Add(entry);
            }

            if (run.Count > 0)
                yield return run;
        }

        private static bool SameUnmatchedKind(ResultEntry first, ResultEntry second) =>
            first.Alignment is not Alignment.Matched && first.Alignment == second.Alignment && first.PathId == second.PathId;

        private IEnumerable<RowResult> Rows()
        {
            var byRef = result.Rows.ToDictionary(row => row.Row);
            return anyOrder ? Sorted(result.Rows.Select(row => row.Row)).Select(row => byRef[row]) : result.Rows;
        }

        // The members of an unmatched entry come in input order, so anyOrder sorts them. A matched entry's members keep
        // the engine's order, except that the copies of one row key, which come in input order, are put in position order.
        private IEnumerable<SourceRef> Members(IEnumerable<SourceRef> members, bool matched) =>
            (anyOrder, matched) switch
            {
                (false, _) => members,
                (true, false) => Sorted(members),
                (true, true) => members.GroupBy(member => (member.Source, member.RowKey)).SelectMany(copies => copies.OrderBy(Position)),
            };

        private IEnumerable<SourceRef> Sorted(IEnumerable<SourceRef> rows) =>
            rows.OrderBy(row => row.Source, StringComparer.Ordinal).ThenBy(row => row.RowKey, StringComparer.Ordinal).ThenBy(Position);

        private int Position(SourceRef row) => Order(row) is { } order ? order[row.Ordinal] : row.Ordinal;

        private IReadOnlyList<int>? Order(SourceRef row) => row.Source is "left" ? left : right;

        private string Ref(SourceRef row) => $"{row.Source}:{(row.RowKey.Length is 0 ? "<no key>" : row.RowKey)}#{Position(row).ToInvariant()}";

        private string Refs(IEnumerable<SourceRef> rows) => $"[{string.Join(", ", rows.Select(Ref))}]";

        private IEnumerable<string> Entry(ResultEntry entry)
        {
            var matched = entry.Alignment is Alignment.Matched;
            return
            [
                $"entry {entry.Id.Value} path={Quote(entry.PathId)} alignment={entry.Alignment.ToInvariant()} composition={entry.Composition.ToInvariant()} outcome={entry.Outcome.ToInvariant()}",
                $"  left={Refs(Members(entry.Left, matched))}",
                $"  right={Refs(Members(entry.Right, matched))}",
                .. entry.Diffs.SelectMany(diff => (IEnumerable<string>)
                [
                    $"  diff {diff.Field.Name}: outcome={diff.Outcome.ToInvariant()} delta={diff.Delta.Kind.ToInvariant()}/{diff.Delta.Number.ToInvariant()}/{diff.Delta.Days.ToInvariant()} tolerance={Quote(diff.Tolerance.Value)} attribution={Quote(diff.Attribution.Value)} attributedTo=[{string.Join(", ", diff.AttributedTo.IsDefault ? [] : diff.AttributedTo)}]",
                    $"    left: {Value(diff.Left)}",
                    $"    right: {Value(diff.Right)}",
                ]),
                $"  committedBy={entry.Explanation.CommittedBy ?? "<none>"}",
                .. entry.Explanation.Trail.Select(attempt =>
                    $"  trail {attempt.PassId}: verdict={attempt.Verdict.ToInvariant()} key={Quote(attempt.Key)} candidates={Refs(Members(attempt.Candidates, matched))} detail={Quote(attempt.Detail)}"),
                $"  hints={entry.Explanation.Hints.Count.ToInvariant()}",
                .. entry.Explanation.Hints.Select(hint => $"  hint {hint.Code}: {hint.Detail}"),
                .. matched
                    ? [.. Canonical("  projection left", result.Projection(entry.Id, Side.Left)), .. Canonical("  projection right", result.Projection(entry.Id, Side.Right))]
                    : Array.Empty<string>(),
                "",
            ];
        }

        private IEnumerable<string> Row(RowResult row) =>
        [
            $"row {Ref(row.Row)} disposition={row.Disposition.ToInvariant()} suppression={row.Suppression?.ToInvariant() ?? "<none>"} validity={row.Validity.ToInvariant()} entry={row.EntryId?.Value ?? "<none>"}",
            .. row.Diagnostics.Select(diagnostic =>
                $"  diagnostic {diagnostic.Code}: severity={diagnostic.Severity.ToInvariant()} rule={diagnostic.RuleId} field={Quote(diagnostic.Field)} raw={Quote(diagnostic.RawText)}"),
            $"  raw: {string.Join(" ", Columns(row.Row).Select(column => $"{column}={Quote(result.Raw(row.Row, column))}"))}",
            .. Canonical("  canonical", result.Canonical(row.Row)),
            .. result.Trace(row.Row).Select(step => $"  trace {step.RuleId}: {step.Field} {Quote(step.Raw)} -> {Quote(step.Canonical)}"),
            "",
        ];

        private IEnumerable<string> Columns(SourceRef row) =>
            [.. (row.Source is "left" ? scenario.Left : scenario.Right).Columns, Unknown];

        // Every declared field, null or not, and one name the profile does not declare: the value the row hands out, what
        // Format makes of it, and the row's own Text and IsNull.
        private IEnumerable<string> Canonical(string title, CanonicalRow row) =>
        [
            $"{title}:",
            .. _fields.Select(field => $"    {field}: {Value(row[field])} Text()={Quote(row.Text(field))} IsNull()={Flag(row.IsNull(field))}"),
        ];

        private string Value(CanonicalValue value) =>
            $"type={value.Type.ToInvariant()} null={Flag(value.IsNull)} number={value.Number.ToInvariant()} date={value.Date.ToInvariant("yyyy-MM-dd")} text={Quote(value.Text)} Format={Quote(result.Format(in value))}";

        // A line is one row label and column label. Its cells are a dictionary, so they are written by measure name.
        private IEnumerable<string> View(GoldenView view) =>
        [
            $"[side by side: {view.Title}] rows={string.Join(",", view.Spec.Rows)} columns={string.Join(",", view.Spec.Columns)} measures={string.Join(",", view.Spec.Measures.Select(measure => measure.Field))} filter={(view.Spec.Filter is { } filter ? $"{filter.Field}={Quote(filter.EqualsValue)}" : "<none>")}",
            .. result.BuildSideBySide(view.Spec).Lines.SelectMany(line => line.Cells.OrderBy(cell => cell.Key, StringComparer.Ordinal).Select(cell =>
                $"{Quote(line.Row)} | {Quote(line.Column)} | {cell.Key}: left={cell.Value.Left.ToInvariant()} right={cell.Value.Right.ToInvariant()} delta={cell.Value.Delta.ToInvariant()} leftOnly={cell.Value.LeftOnly.ToInvariant()} rightOnly={cell.Value.RightOnly.ToInvariant()} matchedDelta={cell.Value.MatchedDelta.ToInvariant()}")),
            "",
        ];

        private static string Quote(string? text) => text is null ? "<null>" : $"\"{text}\"";

        private static string Flag(bool value) => value ? "true" : "false";
    }
}
