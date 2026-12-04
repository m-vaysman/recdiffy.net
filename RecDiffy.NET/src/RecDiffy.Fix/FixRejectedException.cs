namespace RecDiffy.Fix;

/// <summary>Thrown when <see cref="FixOptions.ThrowOnRejected"/> is set and a frame or message is rejected.</summary>
public sealed class FixRejectedException(FixRejected rejected) : Exception($"FIX message rejected: {rejected.Reason}")
{
    public FixRejected Rejected { get; } = rejected;
}
