using System.Globalization;
using RecDiffy.Results;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed class ResultRow(ResultEntry entry, RunContext context)
{
    public ResultEntry Entry { get; } = entry ?? throw new ArgumentNullException(nameof(entry));

    public string Outcome => ResultText.Outcome(Entry);

    public bool IsBreak => Entry.Outcome is FieldOutcome.Break;

    public string Left => ResultText.Rows(Entry.Left, context.Left, context);

    public string Right => ResultText.Rows(Entry.Right, context.Right, context);

    public string Details => ResultText.Details(Entry, context.Result);

    public IReadOnlyList<ExplanationSection> Explain() => ResultText.Explain(Entry, context);
}
