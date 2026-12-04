using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

// Left and Right are in the order of CompiledProfile.LeftRules and RightRules, one entry for each rule. Paths is in the order
// of the document's paths.
internal sealed record ReadContract(ImmutableArray<RuleReads> Left, ImmutableArray<RuleReads> Right, ImmutableArray<PathReads> Paths)
{
    public ImmutableArray<RuleReads> For(Side side) => side is Side.Left ? Left : Right;
}
