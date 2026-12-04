namespace RecDiffy.ThirteenF;

public interface IThirteenFService
{
    Task<IReadOnlyList<ManagerHit>> SearchManagersAsync(string prefix, int take, CancellationToken ct);

    Task<IReadOnlyList<FilingRef>> GetFilingsAsync(string cik, int year, CancellationToken ct);

    Task<QuarterComparison> CompareAsync(string cik, FilingRef prior, FilingRef current, HoldingStatus? filter, int page, int pageSize, CancellationToken ct);
}
