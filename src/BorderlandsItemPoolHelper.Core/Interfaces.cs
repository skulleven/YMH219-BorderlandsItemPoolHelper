namespace BorderlandsItemPoolHelper.Core;

public interface IDropRepository
{
    Task<IReadOnlyList<DropEntry>> GetDropsForMapAsync(string mapCode, Rarity minRarity, CancellationToken ct);
    Task<IReadOnlyList<DropEntry>> GetDropsForItemAsync(int itemId, CancellationToken ct);
    Task<IReadOnlyList<DropEntry>> SearchAsync(string? text, Rarity minRarity, CancellationToken ct);
    Task<IReadOnlyList<DropEntry>> SearchFilteredAsync(DropSearchFilter filter, CancellationToken ct);
    Task<IReadOnlyList<CampaignInfo>> GetCampaignsAsync(CancellationToken ct);
    Task<IReadOnlyList<DropEntry>> GetActiveHuntDropsAsync(CancellationToken ct);
    Task SetHuntTargetAsync(int itemId, int enemyId, bool active, CancellationToken ct);
}

public interface ILocationProvider : IAsyncDisposable
{
    event EventHandler<GameLocation>? LocationChanged;
    event EventHandler<GameHookStatus>? StatusChanged;
    GameHookStatus Status { get; }
    string? CurrentMapCode { get; }
    Task StartAsync(CancellationToken ct);
}

