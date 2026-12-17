using FootballSystem.Shared.Models.Clean;

namespace FootballApi.Repositories.Lineup;

/// <summary>
/// Per-match goal/assist counts for one player, computed from match_events rows.
/// ONE shared helper for both the appearances list (LineupRepository) and the
/// player stats endpoint (PlayerService) so the two can never drift.
/// </summary>
public static class PlayerMatchContribution
{
    /// <summary>
    /// Goals: <c>event_type == "goal"</c> with <c>player_id == playerId</c> (own_goal excluded).
    /// Assists: <c>assist_player_id == playerId</c>, any event type.
    /// Returns match_id -> counts; matches without a contribution are absent
    /// (read with <c>GetValueOrDefault</c>).
    /// </summary>
    public static Dictionary<long, (int Goals, int Assists)> CountByMatch(
        IEnumerable<MatchEventClean> events, long playerId)
    {
        var byMatch = new Dictionary<long, (int Goals, int Assists)>();
        foreach (var e in events)
        {
            var isGoal = e.EventType == "goal" && e.PlayerId == playerId;
            var isAssist = e.AssistPlayerId == playerId;
            if (!isGoal && !isAssist)
                continue;

            var current = byMatch.GetValueOrDefault(e.MatchId);
            byMatch[e.MatchId] = (current.Goals + (isGoal ? 1 : 0), current.Assists + (isAssist ? 1 : 0));
        }

        return byMatch;
    }
}
