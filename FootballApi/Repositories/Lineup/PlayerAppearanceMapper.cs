using FootballApi.Services.Player;
using FootballSystem.Shared.Models.Clean;

namespace FootballApi.Repositories.Lineup;

public static class PlayerAppearanceMapper
{
    public static PlayerAppearanceRecord ToRecord(
        this PlayerAppearanceViewClean row, int goals, int assists,
        int minutesPlayed, bool minuteOutEstimated) => new()
        {
            MatchId = row.MatchId,
            MatchDate = row.MatchDate,
            OpponentName = row.OpponentName,
            CompetitionName = row.CompetitionName,
            PlayedForTeamId = row.PlayedForTeamId,
            IsStarter = row.IsStarter ?? true,
            PositionCode = row.PositionCode,
            RoleId = row.RoleId is { } r ? checked((int)r) : null,
            MinuteIn = row.MinuteIn,
            MinuteOut = row.MinuteOut,
            MinutesPlayed = minutesPlayed,
            MinuteOutEstimated = minuteOutEstimated,
            Goals = goals,
            Assists = assists
        };

    /// <summary>
    /// Maps appearance view rows to records using the shared counting/minutes helpers:
    /// goals/assists via <see cref="PlayerMatchContribution"/> (identical numbers for the
    /// appearances list and the stats endpoint) and minutes via
    /// <see cref="AppearanceMinutes"/> (shootout flag from the matches row).
    /// Duplicate match rows are defended with GroupBy().First() per repo convention.
    /// </summary>
    public static List<PlayerAppearanceRecord> ToRecords(
        this IReadOnlyList<PlayerAppearanceViewClean> rows,
        IReadOnlyList<MatchEventClean> events,
        IReadOnlyList<MatchClean> matches,
        long playerId)
    {
        var contributionByMatch = PlayerMatchContribution.CountByMatch(events, playerId);
        var matchesById = matches.GroupBy(m => m.MatchId).ToDictionary(g => g.Key, g => g.First());

        return rows.Select(row =>
        {
            var (goals, assists) = contributionByMatch.GetValueOrDefault(row.MatchId);
            var matchHadShootout = matchesById.GetValueOrDefault(row.MatchId)?.PenaltyHome is not null;
            var minutes = AppearanceMinutes.Compute(row.IsStarter, row.MinuteIn, row.MinuteOut, matchHadShootout);
            return row.ToRecord(goals, assists, minutes.MinutesPlayed, minutes.MinuteOutEstimated);
        }).ToList();
    }
}
