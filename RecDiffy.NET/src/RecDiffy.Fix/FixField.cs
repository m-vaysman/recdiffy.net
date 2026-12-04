namespace RecDiffy.Fix;

/// <summary>One tag=value field of a FIX message.</summary>
public sealed record FixField(int Tag, string Value);
