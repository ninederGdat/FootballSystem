using FootballApi.Common;
using Xunit;

namespace FotmobSync.Tests.Matches;

public class TeamCodeTests
{
    [Theory]
    [InlineData(8455, "Different Name", "CFC")]
    [InlineData(9848, "Different Name", "RCSA")]
    [InlineData(8456, "Different Name", "MCI")]
    [InlineData(10203, "Different Name", "NFO")]
    public void For_OverrideTeamId_ReturnsOverrideCode(long teamId, string name, string expected)
    {
        Assert.Equal(expected, TeamCode.For(teamId, name));
    }

    [Theory]
    [InlineData(null, "Manchester United", "MU")]
    [InlineData(9999L, "Paris Saint-Germain", "PSG")]
    [InlineData(9999L, "Aston Villa", "AV")]
    [InlineData(9999L, "Liverpool", "LIV")]
    [InlineData(9999L, "Everton", "EVE")]
    [InlineData(9999L, "Tottenham", "TOT")]
    [InlineData(9999L, "Saint-Étienne", "SE")]
    [InlineData(9999L, "1. FC Köln", "FK")]
    [InlineData(9999L, "Köln", "KOL")]
    public void For_FallsBackToName(long? teamId, string name, string expected)
    {
        Assert.Equal(expected, TeamCode.For(teamId, name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Unknown")]
    [InlineData("unknown")]
    public void For_MissingOrUnknownName_ReturnsPlaceholder(string? name)
    {
        Assert.Equal("---", TeamCode.For(null, name));
    }
}
