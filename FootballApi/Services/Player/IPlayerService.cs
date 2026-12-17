namespace FootballApi.Services.Player;

using FootballApi.DTOs.Common;
using FootballApi.DTOs.Players;

public interface IPlayerService
{
    Task<PlayerProfileResponse> GetPlayerProfileAsync(int playerId, CancellationToken ct);
    Task<PagedResponse<PlayerAppearanceResponse>> GetPlayerAppearancesAsync(
        long playerId, int page, int pageSize, CancellationToken ct);

    /// <summary>
    /// Aggregate stats for one player. <paramref name="season"/> null/empty/"all"
    /// (case-insensitive) = all time; an unknown season code throws BadRequestException (400);
    /// an unknown player throws PlayerNotFoundException (404).
    /// </summary>
    Task<PlayerStatsResponse> GetPlayerStatsAsync(long playerId, string? season, CancellationToken ct);
    Task<PagedResponse<PlayerSummaryResponse>> SearchPlayersAsync(
        PlayerSearchQuery query, CancellationToken ct);
}