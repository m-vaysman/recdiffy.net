using System.Text.Json;

namespace RecDiffy;

/// <summary>The shared empty list of diagnostics, for a profile that has nothing the reader ignored.</summary>
internal static class ProfileDiagnostics
{
    public static IReadOnlyList<ProfileDiagnostic> None { get; } = [];
}
