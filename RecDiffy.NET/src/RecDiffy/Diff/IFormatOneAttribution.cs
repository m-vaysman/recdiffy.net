namespace RecDiffy;

/// <summary>
/// An attribution that gave a different explanation before the read contract. A profile of format version 1 never gets a result
/// more favourable than the one that explanation gave, and where the outcome is the same, every other part of the result is the same.
/// </summary>
internal interface IFormatOneAttribution
{
    /// <summary>The attribution as it explained a difference before the read contract.</summary>
    IAttribution FormatOne { get; }
}
