using RecDiffy.Results;

namespace RecDiffy.Excel.Facts;

/// <summary>The values a side carries for each mapped report role.</summary>
internal sealed record RoleValues(IReadOnlyDictionary<ReportRole, FieldValue> Values)
{
    public static RoleValues None { get; } = new(new Dictionary<ReportRole, FieldValue>());

    public bool Any => Values.Count > 0;

    public FieldValue this[ReportRole role] => Values.TryGetValue(role, out var value) ? value : FieldValue.Null;

    public static RoleValues Read(CanonicalRow row, FieldMap map) =>
        new(map.Fields.ToDictionary(pair => pair.Key, pair => FieldValue.Read(row, pair.Value)));
}
