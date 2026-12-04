namespace RecDiffy;

public readonly struct PassContext
{
    internal PassContext(MatchWorkspace workspace) => Workspace = workspace;

    internal MatchWorkspace Workspace { get; }

    public string PassId => Workspace.PassId;

    public bool IsFree(int item) => Workspace.Free.Contains(item);

    public Side SideOf(int item) => Workspace.Items[item].Side;

    // A key a pass author sees is the value form (#338, R2), the same form the trail shows. The scheme-carrying key form
    // stays inside matching.
    public string? KeyOf(int item, IReadOnlyList<string> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return MatchKeys.ValueForm(Workspace.Items[item].Row.Context, fields, Workspace.Schema);
    }

    public bool Vetoed(int left, int right) =>
        MatchKeys.Vetoed(Workspace.Items[left], Workspace.Items[right], Workspace.SharedField, Workspace.Schema);

    public decimal? Number(int item, string field) =>
        Workspace.Items[item].Row.Context.IsNull(field) ? null : Workspace.Items[item].Row.Context.Values[field].Number;
}
