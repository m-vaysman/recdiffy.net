using RecDiffy.ThirteenF;

namespace RecDiffy.ThirteenFDemo.Demo;

public sealed record PageWindow(
    int Page,
    int PageSize,
    int TotalRows,
    int TotalPages,
    int FirstRow,
    int LastRow)
{
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
}
