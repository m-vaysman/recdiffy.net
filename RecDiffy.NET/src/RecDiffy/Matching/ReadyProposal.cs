using System.Collections.Immutable;
using System.Globalization;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

internal sealed record ReadyProposal(MatchProposal Proposal, MatchKey Block);
