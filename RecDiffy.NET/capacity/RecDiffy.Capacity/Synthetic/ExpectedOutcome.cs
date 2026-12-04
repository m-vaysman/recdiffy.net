using System.Globalization;

namespace RecDiffy.Capacity;

internal sealed record ExpectedOutcome(int Matched, int Exact, int Break, int LeftOnly, int RightOnly);
