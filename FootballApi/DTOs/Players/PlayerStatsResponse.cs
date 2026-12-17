namespace FootballApi.DTOs.Players;

/// <summary>Aggregate stats for one player, computed server-side
/// (GET /api/players/{playerId}/stats). Season null = all time.</summary>
public class PlayerStatsResponse
{
    public long PlayerId { get; set; }

    /// <summary>Season code the stats are scoped to; null when the query was all time.</summary>
    public string? Season { get; set; }

    /// <summary>Appearance rows in range: is_starter true or minute_in present (unused substitutes excluded).</summary>
    public int Apps { get; set; }

    /// <summary>Rows where the player was in the starting XI.</summary>
    public int Starts { get; set; }

    /// <summary>Sum of AppearanceMinutes.MinutesPlayed over all appearances in range.</summary>
    public int Minutes { get; set; }

    /// <summary>Wins from the played-for-team perspective (MatchResultResolver);
    /// may be less than Apps because unfinished or scoreless matches are not counted.</summary>
    public int Wins { get; set; }

    public int Draws { get; set; }

    public int Losses { get; set; }

    public int Goals { get; set; }

    public int Assists { get; set; }

    /// <summary>match_events rows with event_type "yellow" and player_id = player.</summary>
    public int YellowCards { get; set; }

    /// <summary>match_events rows with event_type "red" or "yellow_red" and player_id = player.</summary>
    public int RedCards { get; set; }
}
