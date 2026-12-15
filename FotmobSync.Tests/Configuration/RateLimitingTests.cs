using System.Net;
using System.Threading.RateLimiting;
using FootballApi.Common.RateLimiting;
using FootballApi.Configuration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace FotmobSync.Tests.Configuration;

public class RateLimitingTests
{
    private static RateLimitOptions CreateOptions(int permitLimit = 1, int windowSeconds = 60)
        => new() { PermitLimit = permitLimit, WindowSeconds = windowSeconds };

    [Fact]
    public void CreatePartition_AllowsPermitLimitThenRejects()
    {
        var partition = RateLimitSetup.CreatePartition("203.0.113.5", CreateOptions(permitLimit: 2));
        using var limiter = partition.Factory(partition.PartitionKey);

        using var first = limiter.AttemptAcquire();
        using var second = limiter.AttemptAcquire();
        using var third = limiter.AttemptAcquire();

        Assert.True(first.IsAcquired);
        Assert.True(second.IsAcquired);
        Assert.False(third.IsAcquired);
        Assert.True(third.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter));
        Assert.True(retryAfter > TimeSpan.Zero);
    }

    [Fact]
    public void CreatePartition_SeparateKeysHaveSeparateBuckets()
    {
        var options = CreateOptions();
        var first = RateLimitSetup.CreatePartition("198.51.100.1", options);
        var second = RateLimitSetup.CreatePartition("198.51.100.2", options);

        using var firstLimiter = first.Factory(first.PartitionKey);
        using var secondLimiter = second.Factory(second.PartitionKey);

        using var firstLease = firstLimiter.AttemptAcquire();
        using var secondLease = secondLimiter.AttemptAcquire();

        Assert.True(firstLease.IsAcquired);
        Assert.True(secondLease.IsAcquired);
    }

    [Fact]
    public void GetPartitionKey_UsesRemoteIpAddress()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.5");

        Assert.Equal("203.0.113.5", RateLimitSetup.GetPartitionKey(context));
    }

    [Fact]
    public void GetPartitionKey_WithoutRemoteIpAddress_ReturnsUnknown()
    {
        var context = new DefaultHttpContext();

        Assert.Equal("unknown", RateLimitSetup.GetPartitionKey(context));
    }

    [Fact]
    public async Task OnRejected_WritesProblemDetailsWithRetryAfter()
    {
        var limiterOptions = new RateLimiterOptions();
        RateLimitSetup.Apply(limiterOptions);

        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().BuildServiceProvider()
        };
        context.Response.Body = new MemoryStream();

        using var limiter = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
        {
            PermitLimit = 1,
            Window = TimeSpan.FromSeconds(30),
            QueueLimit = 0
        });
        using var acquired = limiter.AttemptAcquire();
        Assert.True(acquired.IsAcquired);
        using var rejected = limiter.AttemptAcquire();
        Assert.False(rejected.IsAcquired);

        await limiterOptions.OnRejected!(new OnRejectedContext
        {
            HttpContext = context,
            Lease = rejected
        }, CancellationToken.None);

        Assert.Equal(StatusCodes.Status429TooManyRequests, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);

        var retryAfter = Assert.Single(context.Response.Headers[HeaderNames.RetryAfter]);
        Assert.InRange(int.Parse(retryAfter!), 1, 30);

        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();

        Assert.Contains("Too Many Requests", body);
        Assert.Contains("too many requests", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OnRejected_ResponseAlreadyStarted_DoesNotWrite()
    {
        var limiterOptions = new RateLimiterOptions();
        RateLimitSetup.Apply(limiterOptions);

        var context = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().BuildServiceProvider()
        };
        context.Response.Body = new MemoryStream();
        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        await limiterOptions.OnRejected!(new OnRejectedContext
        {
            HttpContext = context,
            Lease = new RejectedLease()
        }, CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal(0, context.Response.Body.Length);
    }

    private sealed class StartedResponseFeature : HttpResponseFeature
    {
        public override bool HasStarted => true;
    }

    private sealed class RejectedLease : RateLimitLease
    {
        public override bool IsAcquired => false;

        public override IEnumerable<string> MetadataNames => [];

        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            metadata = null;
            return false;
        }
    }
}
