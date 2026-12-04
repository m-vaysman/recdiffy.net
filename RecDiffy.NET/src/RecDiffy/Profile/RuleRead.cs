using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy;

// One read of a rule. Argument is the argument of the call that names it, or null for a field the rule reads whatever its
// arguments say. WrittenEarlier is true for a field that an earlier rule of the same side writes, and false for a column.
internal sealed record RuleRead(string? Argument, ResolvedRead Read, bool WrittenEarlier);
