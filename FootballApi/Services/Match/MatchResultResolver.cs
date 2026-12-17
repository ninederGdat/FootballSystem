using FootballApi.DTOs.Matches;
using FootballSystem.Shared.Models.Clean;

namespace FootballApi.Services.Match;

public enum MatchResultKind
{
    Win,
    Draw,
    Loss
}

/// <summary>
/// W/D/L for one <c>matches</c> row, from the perspective of the match owner team
/// (<c>matches.team_id</c>). For every <c>player_appearances_v</c> row the owner team
/// equals <c>played_for_team_id</c>, so the player's team perspective is the owner.
///
/// Rules:
/// - Returns null (not counted) when the match is not finished or a score is null;
///   Wins + Draws + Losses may therefore be less than the number of appearances.
/// - The shootout goals are subtracted first (MatchScoreExtensions.RegularScoreHome/Away);
///   a level regular score is then decided by the shootout when both penalty values are
///   known and unequal, otherwise it is a draw.
///
/// MIRROR WARNING: this is the C# twin of matchOutcome() in
/// FootballWeb/src/lib/format.ts (returns "WIN"/"DRAW"/"LOSS" on raw wire scores).
/// The two must stay semantically in sync; change them together.
/// </summary>
public static class MatchResultResolver
{
    /// <summary>Literal produced by MatchMapper.MapStatus (FotmobSync/Mappers/MatchMapper.cs);
    /// no shared status constant exists in the codebase.</summary>
    private const string FinishedStatus = "FINISHED";

    public static MatchResultKind? Resolve(MatchClean match)
    {
        if (match.Status != FinishedStatus)
            return null;
        if (match.ScoreHome is null || match.ScoreAway is null)
            return null;
        if (match.HomeOrAway is not ("home" or "away"))
            return null;

        var regularHome = match.RegularScoreHome();
        var regularAway = match.RegularScoreAway();
        if (regularHome is null || regularAway is null)
            return null;

        var ownerIsHome = match.HomeOrAway == "home";
        var ourRegular = ownerIsHome ? regularHome.Value : regularAway.Value;
        var theirRegular = ownerIsHome ? regularAway.Value : regularHome.Value;

        if (ourRegular != theirRegular)
            return ourRegular > theirRegular ? MatchResultKind.Win : MatchResultKind.Loss;

        if (match.PenaltyHome is { } ourPenaltyCandidate && match.PenaltyAway is { } theirPenaltyCandidate)
        {
            var ourPenalty = ownerIsHome ? ourPenaltyCandidate : theirPenaltyCandidate;
            var theirPenalty = ownerIsHome ? theirPenaltyCandidate : ourPenaltyCandidate;
            if (ourPenalty != theirPenalty)
                return ourPenalty > theirPenalty ? MatchResultKind.Win : MatchResultKind.Loss;
        }

        return MatchResultKind.Draw;
    }
}
