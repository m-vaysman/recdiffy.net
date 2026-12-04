using System.Collections.Immutable;
using System.Globalization;
using System.Linq.Expressions;
using RecDiffy.Results;

namespace RecDiffy;

/// <summary>A matched group of your items. With natural-key passes each side holds one item.</summary>
public sealed record RecMatch<TLeft, TRight>(IReadOnlyList<TLeft> Left, IReadOnlyList<TRight> Right, FieldOutcome Outcome, IReadOnlyList<FieldDiff> Diffs);
