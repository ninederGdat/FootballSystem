using FootballApi.DTOs.Matches;
using FootballApi.Services.Match;
using FootballApi.Services.Player;
using FootballSystem.Shared.Models.Clean;

namespace FootballApi.Repositories.Lineup;

/// <summary>
/// Match-derived context for one appearance row, from the played-for team's
/// perspective (which equals the match owner for every player_appearances_v row).
/// All fields null when the match is missing, unfinished or scoreless.
/// </summary>
public readonly record struct AppearanceMatchContext(
    string? HomeOrAway,
    string? Result,
    int? ScoreFor,
    int? ScoreAgainst,
    int? PenaltyFor,
    int? PenaltyAgainst);

public static class PlayerAppearanceMapper
{
    public static PlayerAppearanceRecord ToRecord(
        this PlayerAppearanceViewClean row, int goals, int assists,
        int minutesPlayed, bool minuteOutEstimated,
        AppearanceMatchContext matchContext = default) => new()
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
            Assists = assists,
            HomeOrAway = matchContext.HomeOrAway,
            Result = matchContext.Result,
            ScoreFor = matchContext.ScoreFor,
            ScoreAgainst = matchContext.ScoreAgainst,
            PenaltyFor = matchContext.PenaltyFor,
            PenaltyAgainst = matchContext.PenaltyAgainst
        };

    /// <summary>
    /// Maps appearance view rows to records using the shared helpers:
    /// goals/assists via <see cref="PlayerMatchContribution"/> (identical numbers
    /// for the appearances list and the stats endpoint), minutes via
    /// <see cref="AppearanceMinutes"/> and the result via the existing
    /// <see cref="MatchResultResolver"/> (no second W/D/L implementation).
    /// The matches come from the same batched fetch as the rows; no extra queries.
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
            var match = matchesById.GetValueOrDefault(row.MatchId);
            var matchHadShootout = match?.PenaltyHome is not null;
            var minutes = AppearanceMinutes.Compute(row.IsStarter, row.MinuteIn, row.MinuteOut, matchHadShootout);
            return row.ToRecord(goals, assists, minutes.MinutesPlayed, minutes.MinuteOutEstimated, ToContext(match));
        }).ToList();
    }

    /// <summary>
    /// Owner-perspective context. The owner is the player's team here
    /// (matches.team_id == played_for_team_id), so "for" = owner side.
    /// </summary>
    private static AppearanceMatchContext ToContext(MatchClean? match)
    {
        if (match is null)
            return default;

        var result = MatchResultResolver.Resolve(match) switch
        {
            MatchResultKind.Win => "W",
            MatchResultKind.Draw => "D",
            MatchResultKind.Loss => "L",
            _ => null
        };
        if (result is null)
            return new AppearanceMatchContext(match.HomeOrAway, null, null, null, null, null);

        var ownerIsHome = match.HomeOrAway == "home";
        var scoreFor = ownerIsHome ? match.RegularScoreHome() : match.RegularScoreAway();
        var scoreAgainst = ownerIsHome ? match.RegularScoreAway() : match.RegularScoreHome();
        var penaltyFor = ownerIsHome ? match.PenaltyHome : match.PenaltyAway;
        var penaltyAgainst = ownerIsHome ? match.PenaltyAway : match.PenaltyHome;

        return new AppearanceMatchContext(match.HomeOrAway, result, scoreFor, scoreAgainst, penaltyFor, penaltyAgainst);
    }
}
