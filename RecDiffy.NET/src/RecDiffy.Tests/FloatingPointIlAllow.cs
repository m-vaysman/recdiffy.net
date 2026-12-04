namespace RecDiffy.Tests;

internal sealed record FloatingPointIlAllow(string Method, string Reason, IReadOnlyList<FloatingPointIlUse> Uses);
