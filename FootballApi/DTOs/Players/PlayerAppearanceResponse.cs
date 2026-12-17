namespace FootballApi.DTOs.Players;

public class PlayerAppearanceResponse
{
    public long MatchId { get; set; }
    public DateTime MatchDate { get; set; }
    public string? OpponentName { get; set; }
    public string? CompetitionName { get; set; }
    public bool IsStarter { get; set; }
    public PlayerPositionResponse PositionPlayed { get; set; } = default!;
    public PlayerTeamResponse? PlayedForTeam { get; set; }  // CLB cầu thủ khoác áo trong trận đó

    public long? RoleId { get; set; }
    public string? RoleName { get; set; }
    public string? RoleShort { get; set; }
    public int? MinuteIn { get; set; }
    public int? MinuteOut { get; set; }
    public int MinutesPlayed { get; set; }
    public bool MinuteOutEstimated { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }

    /// <summary>home/away as stored on the matches row; null when unknown.</summary>
    public string? HomeOrAway { get; set; }

    /// <summary>"W" | "D" | "L" from the played-for team's perspective (shootout decides level games);
    /// null when the match is unfinished or scoreless. ScoreFor/Against are null whenever this is null.</summary>
    public string? Result { get; set; }

    /// <summary>Regular-time score (shootout subtracted) from the played-for team's perspective.</summary>
    public int? ScoreFor { get; set; }

    public int? ScoreAgainst { get; set; }

    /// <summary>Shootout score from the same perspective; both null when there was no shootout.</summary>
    public int? PenaltyFor { get; set; }

    public int? PenaltyAgainst { get; set; }
}