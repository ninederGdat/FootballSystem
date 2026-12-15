using Microsoft.Extensions.Options;

namespace FootballApi.Configuration;

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimiting";

    public int PermitLimit { get; set; } = 60;

    public int WindowSeconds { get; set; } = 60;
}

public sealed class RateLimitOptionsValidator : IValidateOptions<RateLimitOptions>
{
    public ValidateOptionsResult Validate(string? name, RateLimitOptions options)
    {
        if (options is null)
        {
            return ValidateOptionsResult.Fail("Rate limiting configuration is required.");
        }

        var failures = new List<string>();

        if (options.PermitLimit < 1)
        {
            failures.Add("RateLimiting:PermitLimit must be at least 1.");
        }

        if (options.WindowSeconds < 1 || options.WindowSeconds > 3600)
        {
            failures.Add("RateLimiting:WindowSeconds must be between 1 and 3600.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
