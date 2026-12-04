namespace RecDiffy;

/// <summary>How one declared field is combined across the legs of a package.</summary>
/// <param name="Field">The declared field.</param>
/// <param name="Kind">How the legs are combined.</param>
/// <param name="Role">The role <see cref="AggregatorKind.FromRole"/> takes the value from, or the first role of <see cref="AggregatorKind.DifferenceByRole"/>. Null for the other kinds.</param>
/// <param name="OtherRole">The second role of <see cref="AggregatorKind.DifferenceByRole"/>. Null otherwise.</param>
public sealed record ConsolidationAggregator(string Field, AggregatorKind Kind, string? Role, string? OtherRole);
