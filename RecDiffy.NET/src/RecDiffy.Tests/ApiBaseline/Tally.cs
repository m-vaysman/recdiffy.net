using System.Diagnostics.CodeAnalysis;

namespace RecDiffy.Tests.ApiShapes;

#pragma warning disable MA0016, MA0095
// Types with signatures the shipped libraries do not have today. PublicApiShapeTests reads them to check that a change
// of this kind in a shipped library would change its baseline line.
public struct Tally(int[] slots)
{
    public const decimal Rate = 1.25m;

    public const string Unit = "rows";

    public static readonly decimal Loaded = 2.5m;

    private readonly int[] _slots = slots;

    private int _count;

    public readonly int Count => _count;

    public int Total
    {
        readonly get => _count;
        set => _count = value;
    }

    public ref int Last => ref _slots[^1];

    public ref readonly int First => ref _slots[0];

    public readonly int Peek() => _count;

    public void Add(int amount) => _count += amount;

    public ref int Slot(int index) => ref _slots[index];

    public ref readonly int At(int index) => ref _slots[index];

    [UnscopedRef]
    public ref int Own() => ref _count;

    public static int Sum(scoped ReadOnlySpan<int> values) => values.Length;

    public static void Fill(scoped ref Span<int> target, ref readonly int value, in int other) => target.Fill(value + other);
}
