using FootballApi.Services.Player;
using Xunit;

namespace FotmobSync.Tests.Players;

public class AppearanceMinutesTests
{
    [Fact]
    public void Compute_StarterFullMatch_ReturnsRecordedMinutes()
    {
        var result = AppearanceMinutes.Compute(true, 0, 90, matchHadShootout: false);

        Assert.Equal(90, result.MinutesPlayed);
        Assert.False(result.MinuteOutEstimated);
    }

    [Fact]
    public void Compute_SubstituteSegment_ReturnsDifference()
    {
        var result = AppearanceMinutes.Compute(false, 63, 78, matchHadShootout: false);

        Assert.Equal(15, result.MinutesPlayed);
        Assert.False(result.MinuteOutEstimated);
    }

    [Fact]
    public void Compute_NullMinuteOut_NoShootout_EstimatesFullTime()
    {
        var result = AppearanceMinutes.Compute(true, 0, null, matchHadShootout: false);

        Assert.Equal(90, result.MinutesPlayed);
        Assert.True(result.MinuteOutEstimated);
    }

    [Fact]
    public void Compute_NullMinuteOut_Substitute_EstimatesFromEntry()
    {
        var result = AppearanceMinutes.Compute(false, 46, null, matchHadShootout: false);

        Assert.Equal(44, result.MinutesPlayed);
        Assert.True(result.MinuteOutEstimated);
    }

    [Fact]
    public void Compute_NullMinuteOut_ShootoutMatch_CapsAt120()
    {
        var result = AppearanceMinutes.Compute(true, 0, null, matchHadShootout: true);

        Assert.Equal(120, result.MinutesPlayed);
        Assert.True(result.MinuteOutEstimated);
    }

    [Fact]
    public void Compute_BothBoundsNull_EstimatesFromKickOff()
    {
        var regular = AppearanceMinutes.Compute(true, null, null, matchHadShootout: false);
        var shootout = AppearanceMinutes.Compute(true, null, null, matchHadShootout: true);

        Assert.Equal(90, regular.MinutesPlayed);
        Assert.True(regular.MinuteOutEstimated);
        Assert.Equal(120, shootout.MinutesPlayed);
        Assert.True(shootout.MinuteOutEstimated);
    }

    [Fact]
    public void Compute_NullMinuteIn_TreatedAsKickOff()
    {
        var result = AppearanceMinutes.Compute(true, null, 90, matchHadShootout: false);

        Assert.Equal(90, result.MinutesPlayed);
        Assert.False(result.MinuteOutEstimated);
    }

    [Fact]
    public void Compute_InvertedBounds_ClampsToZero()
    {
        var result = AppearanceMinutes.Compute(false, 80, 70, matchHadShootout: false);

        Assert.Equal(0, result.MinutesPlayed);
        Assert.False(result.MinuteOutEstimated);
    }
}
