using System.Globalization;
using RecDiffy.Results;
using RecDiffy.RulePacks.Trading;

using RecDiffy.Tests.Acceptance;

namespace RecDiffy.IO.Tests;

// Runs a source through the engine with a profile that only normalizes, so a test sees what reached the profile:
// one row result per input row, in file order, with its canonical values.
internal static class Probe
{
    public static IReadOnlyList<CanonicalRow> Left(RecordSource left, string fields, string rules)
    {
        var result = Run(left, Empty(), fields, rules);
        return [.. result.Rows.Where(row => row.Row.Source == "left").OrderBy(row => row.Row.Ordinal).Select(row => result.Canonical(row.Row))];
    }

    public static IReconciliationResult Run(RecordSource left, RecordSource right, string fields, string rules) =>
        Reconciler.Run(
            Reconciler.Compile(ProfileDocument.Parse(ProbeProfile(fields, rules)), RuleRegistry.CreateCore()),
            left,
            right,
            ReferenceDataSet.Empty);

    public static RecordSource Empty() => RecordSources.FromObjects("empty", Array.Empty<string>(), new SourceMap<string>());

    private static string ProbeProfile(string fields, string rules) => $$"""
        {
          "formatVersion": 1,
          "profileId": "probe",
          "version": "1.0.0",
          "fields": [ {{fields}} ],
          "normalization": { "left": { {{rules}} }, "right": { {{rules}} } },
          "paths": [ { "id": "all", "route": { "rule": "route.all" } } ]
        }
        """;
}
