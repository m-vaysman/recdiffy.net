using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>What an attribution may say about one field's difference.</summary>
internal enum AttributionVerdict
{
    /// <summary>Every input was accepted, or an input is a Break, and the attribution's arithmetic closes: the attribution gives the outcome.</summary>
    Explained,

    /// <summary>The attribution does not explain the difference: an input differs and the profile did not accept the difference, an input is unknown in format version 1, or the arithmetic does not close. The field keeps its measured outcome.</summary>
    Unavailable,

    /// <summary>Format version 2: an input is unknown, so the explanation can be neither accepted nor refused.</summary>
    Unresolved,
}
