namespace RecDiffy.Tests;

internal sealed record FloatingPointLineAllow(string RelativePath, string LineText, string Reason, int Count = 1);
