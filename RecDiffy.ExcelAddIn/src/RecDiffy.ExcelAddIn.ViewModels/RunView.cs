using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record RunView(string Label, string Identity, IReadOnlyList<SummaryCount> Counts, IReadOnlyList<ResultRow> Rows, IReadOnlyList<string> RowProblems)
{
    public const int ShownRowProblems = 200;

    public bool HasRowProblems => RowProblems.Count > 0;

    public static RunView Of(RunOutcome.Completed run, IReadOnlyList<string> keyFields)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(keyFields);
        var context = new RunContext(run.Result, run.Left, run.Right, keyFields);
        var problems = run.Result.Rows.Where(row => row.Disposition is Disposition.Quarantined).ToArray();
        return new RunView(
            ResultText.Label(run),
            $"Profile {ShortHash(run.Result.Run.ProfileHash)} · RecDiffy engine {run.Result.Run.EngineVersion}",
            ResultText.Counts(run.Result.Summary),
            [.. run.Result.Entries.Select(entry => new ResultRow(entry, context))],
            [
                .. problems.Take(ShownRowProblems).Select(row => ResultText.RowProblem(row, context)),
                .. problems.Length > ShownRowProblems
                    ? [string.Create(CultureInfo.CurrentCulture, $"… and {problems.Length - ShownRowProblems:N0} more.")]
                    : Array.Empty<string>(),
            ]);
    }

    private static string ShortHash(string hash) => hash.Length > 12 ? hash[..12] : hash;
}
