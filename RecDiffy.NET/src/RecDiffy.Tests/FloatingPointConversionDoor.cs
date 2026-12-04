namespace RecDiffy.Tests;

internal sealed record FloatingPointConversionDoor(string Method, string Reason, IReadOnlyList<FloatingPointDoorCaller> Callers);
