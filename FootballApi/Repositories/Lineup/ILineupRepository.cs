using FootballApi.Repositories.Lineup;
using FootballSystem.Shared.Models.Clean;

/// <summary>
/// Everything the stats endpoint aggregates for one player: appearance rows
/// (mapped with the shared contribution/minutes helpers), the matches behind
/// them (for W/D/L + shootout flag) and the raw events (for cards).
/// FK joins stay in the repository layer per repo convention.
/// </summary>
public record PlayerStatsData(
    IReadOnlyList<PlayerAppearanceRecord> Items,
    IReadOnlyList<MatchClean> Matches,
    IReadOnlyList<MatchEventClean> Events);

public interface ILineupRepository
{
    Task<LineupClean?> GetLineupByMatchIdAsync(long matchId, CancellationToken ct = default);
    Task<FormationClean?> GetFormationByIdAsync(long formationId, CancellationToken ct = default);
    Task<List<LineupPlayerClean>> GetLineupPlayersAsync(long lineupId, CancellationToken ct = default);
    Task<List<PlayerClean>> GetPlayersByIdsAsync(List<long> playerIds, CancellationToken ct = default);

    Task<(List<PlayerAppearanceRecord> Items, int TotalCount)> GetPlayerAppearancesAsync(
        long playerId, int page, int pageSize, CancellationToken ct = default);

    /// <summary>
    /// All appearance rows for a player within an optional match_date range
    /// (<c>&gt;= fromDate</c>, <c>&lt; toDate</c>, yyyy-MM-dd), unpaged and
    /// deterministically ordered (match_date desc, match_id desc, lineup_player_id desc).
    /// No .Count() before .Get() per repo convention.
    /// </summary>
    Task<PlayerStatsData> GetPlayerStatsDataAsync(
        long playerId, DateTime? fromDate, DateTime? toDate, CancellationToken ct = default);

    Task<List<LineupClean>> GetByIdsAsync(List<long> lineupIds, CancellationToken ct = default);
}