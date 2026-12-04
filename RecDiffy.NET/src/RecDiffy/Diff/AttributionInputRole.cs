using System.Collections.Immutable;

namespace RecDiffy;

/// <summary>How an attribution uses a field it reads.</summary>
public enum AttributionInputRole
{
    /// <summary>A number the attribution's arithmetic adds, subtracts or multiplies.</summary>
    Term,

    /// <summary>A value that selects which formula the attribution applies, such as an asset class or a side.</summary>
    Selector,
}
