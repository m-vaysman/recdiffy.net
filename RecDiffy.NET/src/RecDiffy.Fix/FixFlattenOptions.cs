using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;

namespace RecDiffy.Fix;

/// <summary>How messages become rows.</summary>
/// <param name="Grain">The count tag of the repeating group whose entries become rows, such as 78 for accounts; null for one row per message.</param>
/// <param name="Filter">Which messages to keep; null keeps every application message.</param>
/// <param name="Keys">Composite columns: each name gets the values of its tags joined with '|', or null when any tag is missing. A row key can be one of them, such as Key = 70|79 for an account row.</param>
/// <param name="Reference">A message's ID tag and the tag that refers to an earlier message, such as (70, 72). At a group grain, a message that refers to an earlier one but has no entries of its own stands for each entry of the earlier one.</param>
public sealed record FixFlattenOptions(
    int? Grain = null,
    FixFilter? Filter = null,
    IReadOnlyDictionary<string, IReadOnlyList<int>>? Keys = null,
    (int Id, int Ref)? Reference = null);
