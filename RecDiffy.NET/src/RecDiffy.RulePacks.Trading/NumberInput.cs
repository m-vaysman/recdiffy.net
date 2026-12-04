using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

internal readonly record struct NumberInput(InputState State, decimal Number, EmptyReason Why, string? Refusal, string? RawText)
{
    public static NumberInput Blank { get; } = new(InputState.Blank, 0m, EmptyReason.NotEmpty, null, null);

    public static NumberInput Of(decimal number) => new(InputState.Value, number, EmptyReason.NotEmpty, null, null);

    public static NumberInput Unknown(EmptyReason why) => new(InputState.Unknown, 0m, why, null, null);

    public static NumberInput Unreadable(string refusal, string? rawText) => new(InputState.Unknown, 0m, EmptyReason.Unreadable, refusal, rawText);
}
