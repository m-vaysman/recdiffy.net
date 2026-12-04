namespace RecDiffy;

internal sealed class MatchProposal(IReadOnlyList<int> left, IReadOnlyList<int> right, string key)
{
    public IReadOnlyList<int> Left { get; } = left;

    public IReadOnlyList<int> Right { get; } = right;

    public string Key { get; } = key;
}
