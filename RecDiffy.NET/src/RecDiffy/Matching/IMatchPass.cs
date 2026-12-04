namespace RecDiffy;

// A pass proposes groups. The orchestrator commits them. The pass does not consume rows itself.
public interface IMatchPass
{
    string PassId { get; }

    PassCardinality Cardinality { get; }

    void Propose(in PassContext context, ProposalSink sink);
}
