namespace RecDiffy;

/// <summary>How a side collapses a lifecycle of events into one row, as compiled. A field name left out of the profile has its default here.</summary>
/// <param name="ActionField">The declared field that holds each row's action.</param>
/// <param name="TargetField">The declared field that holds the identifier an event acts on.</param>
/// <param name="ScopeField">The declared field that scopes an identifier.</param>
/// <param name="CorrTarget">The action text that marks a correction. <c>corrTarget</c> in the profile, or its older name <c>corrPointsAt</c>.</param>
public sealed record ConsolidationLifecycle(string ActionField, string TargetField, string ScopeField, string CorrTarget);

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

/// <summary>How one declared field is combined across the legs of a package.</summary>
/// <param name="Field">The declared field.</param>
/// <param name="Kind">How the legs are combined.</param>
/// <param name="Role">The role <see cref="AggregatorKind.FromRole"/> takes the value from, or the first role of <see cref="AggregatorKind.DifferenceByRole"/>. Null for the other kinds.</param>
/// <param name="OtherRole">The second role of <see cref="AggregatorKind.DifferenceByRole"/>. Null otherwise.</param>
public sealed record ConsolidationAggregator(string Field, AggregatorKind Kind, string? Role, string? OtherRole);

/// <summary>How the legs of a package are combined into one value.</summary>
public enum AggregatorKind
{
    /// <summary>The legs must agree, and the value is the one they share.</summary>
    Same,

    /// <summary>The sum of the legs.</summary>
    Sum,

    /// <summary>The value of the leg with the named role.</summary>
    FromRole,

    /// <summary>The value of the first named role minus the value of the second.</summary>
    DifferenceByRole,
}
