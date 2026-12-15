using FootballApi.Configuration;
using Xunit;

namespace FotmobSync.Tests.Configuration;

public class RateLimitOptionsValidatorTests
{
    private readonly RateLimitOptionsValidator _validator = new();

    [Fact]
    public void Validate_Defaults_ReturnsSuccess()
    {
        var result = _validator.Validate(null, new RateLimitOptions());

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_NonPositivePermitLimit_Fails(int permitLimit)
    {
        var result = _validator.Validate(null, new RateLimitOptions { PermitLimit = permitLimit });

        Assert.False(result.Succeeded);
        Assert.Contains("PermitLimit", result.FailureMessage!);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(3601)]
    public void Validate_WindowSecondsOutOfRange_Fails(int windowSeconds)
    {
        var result = _validator.Validate(null, new RateLimitOptions { WindowSeconds = windowSeconds });

        Assert.False(result.Succeeded);
        Assert.Contains("WindowSeconds", result.FailureMessage!);
    }

    [Fact]
    public void Validate_NullOptions_Fails()
    {
        var result = _validator.Validate(null, null!);

        Assert.False(result.Succeeded);
    }
}
