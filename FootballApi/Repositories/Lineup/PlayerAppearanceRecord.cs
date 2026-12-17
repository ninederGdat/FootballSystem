namespace FootballApi.Repositories.Lineup;

public class PlayerAppearanceRecord
{
    public long MatchId { get; set; }
    public DateTime MatchDate { get; set; }
    public string? OpponentName { get; set; }
    public string? CompetitionName { get; set; }
    public long? PlayedForTeamId { get; set; }
    public bool IsStarter { get; set; }
    public string? PositionCode { get; set; }
    public int? RoleId { get; set; }
    public int? MinuteIn { get; set; }
    public int? MinuteOut { get; set; }
    public int MinutesPlayed { get; set; }
    public bool MinuteOutEstimated { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    public string? HomeOrAway { get; set; }
    public string? Result { get; set; }
    public int? ScoreFor { get; set; }
    public int? ScoreAgainst { get; set; }
    public int? PenaltyFor { get; set; }
    public int? PenaltyAgainst { get; set; }
}