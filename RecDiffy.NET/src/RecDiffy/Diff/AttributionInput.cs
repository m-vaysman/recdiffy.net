using System.Collections.Immutable;

namespace RecDiffy;

/// <summary>One field an attribution reads, beside the field it explains.</summary>
/// <param name="Field">The field's name.</param>
/// <param name="Role">How the attribution uses the field.</param>
internal sealed record AttributionInput(string Field, AttributionInputRole Role);
