namespace RecDiffy;

/// <summary>How a side collapses a lifecycle of events into one row, as compiled. A field name left out of the profile has its default here.</summary>
/// <param name="ActionField">The declared field that holds each row's action.</param>
/// <param name="TargetField">The declared field that holds the identifier an event acts on.</param>
/// <param name="ScopeField">The declared field that scopes an identifier.</param>
/// <param name="CorrTarget">The action text that marks a correction. <c>corrTarget</c> in the profile, or its older name <c>corrPointsAt</c>.</param>
public sealed record ConsolidationLifecycle(string ActionField, string TargetField, string ScopeField, string CorrTarget);
