using System.Collections.Immutable;
using RecDiffy.Rules;

namespace RecDiffy.Results;

public enum FieldOutcome
{
    NotCompared,
    Exact,
    WithinTolerance,
    Break,

    /// <summary>Profile format version 2 only. The engine could not establish whether the field agrees: a value is unknown, or whether the field applies or may be given a tolerance is unknown. An unknown is never an agreement.</summary>
    Unresolved,

    /// <summary>Profile format version 2 only, for a matched entry. Identity is established and nothing more is claimed: no field the entry compares was measured except those the committing pass matched on, because the profile owed no comparison or left each one out.</summary>
    NothingCompared,
}
