using System.Collections.Immutable;

namespace RecDiffy;

/// <summary>What the value of a rule argument names.</summary>
internal enum ReadTarget
{
    /// <summary>A source column of the side's file.</summary>
    Column,

    /// <summary>A declared field.</summary>
    Field,

    /// <summary>The source column of that name when the side lists one, and otherwise the declared field of that name.</summary>
    ColumnElseField,
}
