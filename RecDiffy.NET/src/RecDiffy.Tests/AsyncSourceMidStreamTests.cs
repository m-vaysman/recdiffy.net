using System.Globalization;
using System.Runtime.CompilerServices;

namespace RecDiffy.Tests;

// #116 "untested but holds" item 3: an async source that fails or is cancelled after it has yielded rows.
public class AsyncSourceMidStreamTests
{
    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    public async Task An_async_source_that_throws_partway_fails_the_run_with_its_own_exception(string failing)
    {
        var failure = new InvalidOperationException("The feed dropped after one row.");
        var left = failing is "left" ? MidStream.ThrowsAfterFirst("L", failure) : MidStream.Rows("L", 3);
        var right = failing is "right" ? MidStream.ThrowsAfterFirst("R", failure) : MidStream.Rows("R", 3);

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Reconciler.RunAsync(MidStream.Profile(), MidStream.Source("left", left), MidStream.Source("right", right), ReferenceDataSet.Empty));

        Assert.Same(failure, thrown);
    }

    [Fact]
    public async Task An_async_source_sees_the_run_token_when_the_run_is_cancelled_partway()
    {
        using var source = new CancellationTokenSource();
        var seen = new MidStream.Seen();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Reconciler.RunAsync(
                MidStream.Profile(),
                MidStream.Source("left", MidStream.CancelsAfterFirst(source, seen)),
                MidStream.Source("right", MidStream.Rows("R", 1)),
                ReferenceDataSet.Empty,
                cancellationToken: source.Token));

        Assert.True(seen.Cancelled);
    }

    // The sync object source checks the token before each row, so a source that ignores the token is not drained.
    [Fact]
    public void A_sync_source_is_not_read_further_once_the_run_is_cancelled()
    {
        using var source = new CancellationTokenSource();
        var pulled = new MidStream.Pulled();

        Assert.Throws<OperationCanceledException>(() =>
            Reconciler.Run(
                MidStream.Profile(),
                RecordSources.FromObjects("left", MidStream.CancelsThenKeepsYielding(source, pulled), MidStream.Map),
                RecordSources.FromObjects("right", [("R1", "1")], MidStream.Map),
                ReferenceDataSet.Empty,
                cancellationToken: source.Token));

        Assert.InRange(pulled.Count, 2, 3);
    }
}
