namespace RecDiffy.Fix;

/// <summary>How to read and flatten FIX.</summary>
/// <param name="OurCompId">Your own SenderCompID/TargetCompID; the other party of each message is its counterparty.</param>
/// <param name="Delimiter">The field separator: SOH on the wire, often '|' in logs. A '|' log is checked as if it held SOH.</param>
/// <param name="ThrowOnRejected">Throw on the first rejected frame or message instead of labelling it.</param>
public sealed record FixOptions(string OurCompId, char Delimiter = FixOptions.Soh, bool ThrowOnRejected = false)
{
    public const char Soh = '\u0001';
}
