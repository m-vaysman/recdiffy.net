using System.Text.Json.Serialization;
using RecDiffy.Rules;

namespace RecDiffy;

/// <summary>What a read names: a column of the side's source, or a declared field.</summary>
public enum ReadSource
{
    /// <summary>A source column the side lists in <c>sources.&lt;side&gt;.columns</c>.</summary>
    Column,

    /// <summary>A declared field.</summary>
    Field,
}
