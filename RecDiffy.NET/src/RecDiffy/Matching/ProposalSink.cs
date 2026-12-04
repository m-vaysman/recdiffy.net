namespace RecDiffy;

public sealed class ProposalSink
{
    internal List<MatchProposal> Proposals { get; } = [];

    public void Propose(IReadOnlyList<int> left, IReadOnlyList<int> right, string key)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(key);
        Proposals.Add(new MatchProposal(left, right, key));
    }
}
