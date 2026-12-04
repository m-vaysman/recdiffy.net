using System.Text.Json.Serialization;
using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>One field an attribution reads, beside the field it explains.</summary>
/// <param name="Role">How the attribution uses the field.</param>
/// <param name="Read">What is read. An attribution reads fields only.</param>
public sealed record AttributionInputPlan(AttributionInputRole Role, ReadPlan Read);
