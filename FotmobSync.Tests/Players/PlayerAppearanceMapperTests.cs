using FootballApi.Repositories.Lineup;
using FootballSystem.Shared.Models.Clean;
using Xunit;

namespace FotmobSync.Tests.Players;

public class PlayerAppearanceMapperTests
{
    private const long PlayerId = 1;

    private static PlayerAppearanceViewClean Row(
        bool? isStarter = true, long? roleId = null, long matchId = 99) => new()
        {
            LineupPlayerId = 10,
            PlayerId = PlayerId,
            LineupId = 5,
            MatchId = matchId,
            MatchDate = new DateTime(2026, 11, 8, 15, 0, 0, DateTimeKind.Utc),
            OpponentName = "Liverpool",
            CompetitionName = "Carabao Cup",
            PlayedForTeamId = 8455,
            IsStarter = isStarter,
            PositionCode = "CM",
            RoleId = roleId,
            MinuteIn = 0,
            MinuteOut = 78
        };

    private static MatchClean Match(
        string homeOrAway, int? scoreHome, int? scoreAway,
        int? penaltyHome = null, int? penaltyAway = null, string status = "FINISHED") => new()
    {
        MatchId = 99,
        TeamId = 8455,
        OpponentName = "Liverpool",
        MatchDate = new DateTime(2026, 11, 8, 15, 0, 0, DateTimeKind.Utc),
        HomeOrAway = homeOrAway,
        ScoreHome = scoreHome,
        ScoreAway = scoreAway,
        PenaltyHome = penaltyHome,
        PenaltyAway = penaltyAway,
        Status = status
    };

    [Fact]
    public void ToRecord_CopiesAllFieldsAndGoalAssistCounts()
    {
        var record = Row(roleId: 7).ToRecord(goals: 2, assists: 1, minutesPlayed: 78, minuteOutEstimated: false);

        Assert.Equal(99, record.MatchId);
        Assert.Equal(new DateTime(2026, 11, 8, 15, 0, 0, DateTimeKind.Utc), record.MatchDate);
        Assert.Equal("Liverpool", record.OpponentName);
        Assert.Equal("Carabao Cup", record.CompetitionName);
        Assert.Equal(8455, record.PlayedForTeamId);
        Assert.True(record.IsStarter);
        Assert.Equal("CM", record.PositionCode);
        Assert.Equal(7, record.RoleId);
        Assert.Equal(0, record.MinuteIn);
        Assert.Equal(78, record.MinuteOut);
        Assert.Equal(78, record.MinutesPlayed);
        Assert.False(record.MinuteOutEstimated);
        Assert.Equal(2, record.Goals);
        Assert.Equal(1, record.Assists);
    }

    [Fact]
    public void ToRecord_NullIsStarter_DefaultsToTrue()
    {
        Assert.True(Row(isStarter: null).ToRecord(0, 0, 0, false).IsStarter);
    }

    [Fact]
    public void ToRecord_NullRoleId_StaysNull()
    {
        Assert.Null(Row(roleId: null).ToRecord(0, 0, 0, false).RoleId);
    }

    [Fact]
    public void ToRecord_RoleIdOutsideIntRange_Throws()
    {
        Assert.Throws<OverflowException>(() => Row(roleId: long.MaxValue).ToRecord(0, 0, 0, false));
    }

    [Fact]
    public void ToRecords_HomePerspectiveWin_PopulatesResultAndScores()
    {
        var records = new List<PlayerAppearanceViewClean> { Row() }
            .ToRecords([], [Match("home", 2, 1)], PlayerId);

        var record = records.Single();
        Assert.Equal("home", record.HomeOrAway);
        Assert.Equal("W", record.Result);
        Assert.Equal(2, record.ScoreFor);
        Assert.Equal(1, record.ScoreAgainst);
        Assert.Null(record.PenaltyFor);
        Assert.Null(record.PenaltyAgainst);
    }

    [Fact]
    public void ToRecords_AwayPerspectiveWin_FlipsScores()
    {
        var records = new List<PlayerAppearanceViewClean> { Row() }
            .ToRecords([], [Match("away", 1, 2)], PlayerId);

        var record = records.Single();
        Assert.Equal("away", record.HomeOrAway);
        Assert.Equal("W", record.Result);
        Assert.Equal(2, record.ScoreFor);
        Assert.Equal(1, record.ScoreAgainst);
    }

    [Fact]
    public void ToRecords_AwayPerspectiveLoss_FlipsScores()
    {
        var records = new List<PlayerAppearanceViewClean> { Row() }
            .ToRecords([], [Match("away", 3, 1)], PlayerId);

        var record = records.Single();
        Assert.Equal("L", record.Result);
        Assert.Equal(1, record.ScoreFor);
        Assert.Equal(3, record.ScoreAgainst);
    }

    [Fact]
    public void ToRecords_ShootoutWin_KeepsRegularScoresAndPopulatesPenalties()
    {
        // 1-1 after penalties included on the wire (7-6); owner won 6-5.
        var records = new List<PlayerAppearanceViewClean> { Row() }
            .ToRecords([], [Match("home", 7, 6, penaltyHome: 6, penaltyAway: 5)], PlayerId);

        var record = records.Single();
        Assert.Equal("W", record.Result);
        Assert.Equal(1, record.ScoreFor);
        Assert.Equal(1, record.ScoreAgainst);
        Assert.Equal(6, record.PenaltyFor);
        Assert.Equal(5, record.PenaltyAgainst);
    }

    [Fact]
    public void ToRecords_ShootoutLoss_PenaltiesFromOwnerPerspective()
    {
        var records = new List<PlayerAppearanceViewClean> { Row() }
            .ToRecords([], [Match("away", 7, 6, penaltyHome: 6, penaltyAway: 5)], PlayerId);

        var record = records.Single();
        Assert.Equal("L", record.Result);
        Assert.Equal(1, record.ScoreFor);
        Assert.Equal(1, record.ScoreAgainst);
        Assert.Equal(5, record.PenaltyFor);
        Assert.Equal(6, record.PenaltyAgainst);
    }

    [Fact]
    public void ToRecords_UnfinishedMatch_ResultAndScoresNull()
    {
        var records = new List<PlayerAppearanceViewClean> { Row() }
            .ToRecords([], [Match("home", 1, 1, status: "ONGOING")], PlayerId);

        var record = records.Single();
        Assert.Equal("home", record.HomeOrAway);
        Assert.Null(record.Result);
        Assert.Null(record.ScoreFor);
        Assert.Null(record.ScoreAgainst);
        Assert.Null(record.PenaltyFor);
        Assert.Null(record.PenaltyAgainst);
    }

    [Fact]
    public void ToRecords_MissingMatchRow_AllContextFieldsNull()
    {
        var records = new List<PlayerAppearanceViewClean> { Row() }.ToRecords([], [], PlayerId);

        var record = records.Single();
        Assert.Null(record.HomeOrAway);
        Assert.Null(record.Result);
        Assert.Null(record.ScoreFor);
        Assert.Null(record.ScoreAgainst);
        Assert.Null(record.PenaltyFor);
        Assert.Null(record.PenaltyAgainst);
    }
}