using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public sealed record Explanation(string? CommittedBy, IReadOnlyList<PassAttempt> Trail, IReadOnlyList<Hint> Hints);
