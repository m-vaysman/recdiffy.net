namespace RecDiffy.Fix;

/// <summary>A FIX message that passed every check, with its fields in wire order.</summary>
public sealed record FixMessage(IReadOnlyList<FixField> Fields, string Text)
{
    public string BeginString => Get(8) ?? "";

    public string MsgType => Get(35) ?? "";

    /// <summary>The first value of a tag, or null when the message lacks it.</summary>
    public string? Get(int tag) => Fields.FirstOrDefault(field => field.Tag == tag)?.Value;

    /// <summary>Every value of a tag, in wire order.</summary>
    public IReadOnlyList<string> GetAll(int tag) => [.. Fields.Where(field => field.Tag == tag).Select(field => field.Value)];
}
