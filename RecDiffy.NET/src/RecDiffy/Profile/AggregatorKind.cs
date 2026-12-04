namespace RecDiffy;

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
