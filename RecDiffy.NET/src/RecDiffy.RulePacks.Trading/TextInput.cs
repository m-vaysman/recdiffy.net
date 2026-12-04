using System.Globalization;
using RecDiffy.Rules;

namespace RecDiffy.RulePacks.Trading;

internal readonly record struct TextInput(InputState State, string? Text, EmptyReason Why)
{
    public static TextInput Blank { get; } = new(InputState.Blank, null, EmptyReason.NotEmpty);

    public static TextInput Of(string text) => new(InputState.Value, text, EmptyReason.NotEmpty);

    public static TextInput Unknown(EmptyReason why) => new(InputState.Unknown, null, why);
}
