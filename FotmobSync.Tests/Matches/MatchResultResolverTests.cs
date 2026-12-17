using FootballApi.Services.Match;
using FootballSystem.Shared.Models.Clean;
using Xunit;

namespace FotmobSync.Tests.Matches;

public class MatchResultResolverTests
{
    private static MatchClean Match(
        string homeOrAway,
        int? scoreHome,
        int? scoreAway,
        int? penaltyHome = null,
        int? penaltyAway = null,
        string status = "FINISHED") => new()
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

    [Theory]
    [InlineData("home", 2, 1, MatchResultKind.Win)]
    [InlineData("home", 1, 1, MatchResultKind.Draw)]
    [InlineData("home", 0, 3, MatchResultKind.Loss)]
    [InlineData("away", 1, 2, MatchResultKind.Win)]
    [InlineData("away", 2, 2, MatchResultKind.Draw)]
    [InlineData("away", 3, 0, MatchResultKind.Loss)]
    public void Resolve_ScoreDecides_FromOwnerPerspective(
        string homeOrAway, int scoreHome, int scoreAway, MatchResultKind expected)
    {
        var result = MatchResultResolver.Resolve(Match(homeOrAway, scoreHome, scoreAway));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Resolve_LevelWithHomeShootoutWin_Win()
    {
        // 1-1 after penalties included (7-6 wire); owner is home and won the shootout 6-5.
        var result = MatchResultResolver.Resolve(Match("home", 7, 6, penaltyHome: 6, penaltyAway: 5));

        Assert.Equal(MatchResultKind.Win, result);
    }

    [Fact]
    public void Resolve_LevelWithAwayShootoutWin_WinForAwayOwner()
    {
        // Owner is away; away won the shootout 6-5.
        var result = MatchResultResolver.Resolve(Match("away", 6, 7, penaltyHome: 5, penaltyAway: 6));

        Assert.Equal(MatchResultKind.Win, result);
    }

    [Fact]
    public void Resolve_LevelWithHomeShootoutWin_LossForAwayOwner()
    {
        // Owner is away; home won the shootout 6-5.
        var result = MatchResultResolver.Resolve(Match("away", 7, 6, penaltyHome: 6, penaltyAway: 5));

        Assert.Equal(MatchResultKind.Loss, result);
    }

    [Fact]
    public void Resolve_LevelWithEqualPenaltyValues_Draw()
    {
        var result = MatchResultResolver.Resolve(Match("home", 4, 4, penaltyHome: 3, penaltyAway: 3));

        Assert.Equal(MatchResultKind.Draw, result);
    }

    [Fact]
    public void Resolve_OneSidedPenaltyColumns_RegularScoreDecides()
    {
        // Impossible in practice: matches_penalty_check (db/schema.sql) forces
        // (penalty_home IS NULL) = (penalty_away IS NULL). Documented behavior
        // if inconsistent data ever appears: regular subtraction decides.
        var result = MatchResultResolver.Resolve(Match("home", 2, 2, penaltyHome: null, penaltyAway: 4));

        Assert.Equal(MatchResultKind.Win, result);
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(1, null)]
    public void Resolve_NullScore_ReturnsNull(int? scoreHome, int? scoreAway)
    {
        Assert.Null(MatchResultResolver.Resolve(Match("home", scoreHome, scoreAway)));
    }

    [Theory]
    [InlineData("ONGOING")]
    [InlineData("UPCOMING")]
    public void Resolve_NotFinished_ReturnsNull(string status)
    {
        Assert.Null(MatchResultResolver.Resolve(Match("home", 2, 1, status: status)));
    }

    [Fact]
    public void Resolve_UnknownHomeOrAway_ReturnsNull()
    {
        Assert.Null(MatchResultResolver.Resolve(Match("neutral", 2, 1)));
    }
}
