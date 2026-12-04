using System.Globalization;
using System.Text.RegularExpressions;

namespace RecDiffy.ExcelAddIn.InstallerActions;

public sealed class OpenChanges(IReadOnlyList<KeyValuePair<string, string>> writes, IReadOnlyList<string> deletes)
{
    public IReadOnlyList<KeyValuePair<string, string>> Writes { get; } = writes;

    public IReadOnlyList<string> Deletes { get; } = deletes;

    public bool IsEmpty => Writes.Count == 0 && Deletes.Count == 0;
}
