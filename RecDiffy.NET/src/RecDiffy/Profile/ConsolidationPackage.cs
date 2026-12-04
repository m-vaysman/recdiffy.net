namespace RecDiffy;

/// <summary>How a side merges the legs of a package into one row, as compiled.</summary>
/// <param name="LinkField">The declared field that links the legs of one package.</param>
/// <param name="RoleField">The declared field that names each leg's role.</param>
/// <param name="RequiredRoles">The roles a package must have for its legs to merge.</param>
/// <param name="Aggregators">What each aggregated field becomes, in the order the profile lists them.</param>
public sealed record ConsolidationPackage(
    string LinkField,
    string RoleField,
    IReadOnlyList<string> RequiredRoles,
    IReadOnlyList<ConsolidationAggregator> Aggregators);
