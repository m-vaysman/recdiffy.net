using System.Globalization;
using RecDiffy.Results;
using RecDiffy.Rules;

namespace RecDiffy;

public static class Reconciler
{
    public static CompiledProfile Compile(ProfileDocument document, RuleRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(registry);
        // The one place the server's culture is read: once, here, for every side that declares none (#158).
        return ProfileCompiler.Compile(document, registry, CultureInfo.CurrentCulture) switch
        {
            { Errors: [] } outcome => outcome.Profile!,
            var failed => throw new ProfileCompileException(failed.Errors),
        };
    }

    public static IReconciliationResult Run(
        CompiledProfile profile,
        RecordSource left,
        RecordSource right,
        ReferenceDataSet referenceData,
        RunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(referenceData);
        return RunPipeline.Execute(
            profile,
            left.Materialize("left", Key(profile, "left"), Columns(profile, "left"), cancellationToken),
            right.Materialize("right", Key(profile, "right"), Columns(profile, "right"), cancellationToken),
            referenceData,
            options ?? new RunOptions(),
            cancellationToken);
    }

    public static async Task<IReconciliationResult> RunAsync(
        CompiledProfile profile,
        RecordSource left,
        RecordSource right,
        ReferenceDataSet referenceData,
        RunOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ArgumentNullException.ThrowIfNull(referenceData);
        _ = options;
        cancellationToken.ThrowIfCancellationRequested();
        var leftRows = await left.MaterializeAsync("left", Key(profile, "left"), Columns(profile, "left"), cancellationToken).ConfigureAwait(false);
        var rightRows = await right.MaterializeAsync("right", Key(profile, "right"), Columns(profile, "right"), cancellationToken).ConfigureAwait(false);
        return RunPipeline.Execute(profile, leftRows, rightRows, referenceData, options ?? new RunOptions(), cancellationToken);
    }

    private static IReadOnlyList<string>? Columns(CompiledProfile profile, string side) =>
        profile.Document.SourceColumns.GetValueOrDefault(side);

    private static string Key(CompiledProfile profile, string side) =>
        profile.Document.SourceKeys.TryGetValue(side, out var key) ? key : "";
}
