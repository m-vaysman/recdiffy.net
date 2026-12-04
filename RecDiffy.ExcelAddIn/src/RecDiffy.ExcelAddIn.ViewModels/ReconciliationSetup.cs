using System.Text.Json.Serialization;

namespace RecDiffy.ExcelAddIn.ViewModels;

public sealed record ReconciliationSetup(SideSetup Left, SideSetup Right, ProfileDocument Profile)
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyOrder(-1)]
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public bool Equals(ReconciliationSetup? other) =>
        other is not null
        && SchemaVersion == other.SchemaVersion
        && Left == other.Left
        && Right == other.Right
        && string.Equals(Profile.ToJson(indented: false), other.Profile.ToJson(indented: false), StringComparison.Ordinal);

    public override int GetHashCode() => HashCode.Combine(SchemaVersion, Left, Right, Profile.ToJson(indented: false));
}
