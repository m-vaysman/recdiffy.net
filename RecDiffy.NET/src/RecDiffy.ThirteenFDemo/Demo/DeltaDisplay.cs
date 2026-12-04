using RecDiffy.ThirteenF;

namespace RecDiffy.ThirteenFDemo.Demo;

public sealed record DeltaDisplay(string Text, DeltaKind Kind)
{
    public string CssClass => Kind switch
    {
        DeltaKind.Up => "delta-up",
        DeltaKind.Down => "delta-down",
        DeltaKind.Flat => "delta-flat",
        _ => "delta-none",
    };
}
