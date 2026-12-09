// Infrastructure/External/FotmobBrowserClient.cs
using FotmobSync.Models.Raw;
using Microsoft.Playwright;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FotmobSync.Infrastructure.External;

public class FotmobBrowserClient : IAsyncDisposable
{
    private readonly ILogger<FotmobBrowserClient> _logger;
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public FotmobBrowserClient(ILogger<FotmobBrowserClient> logger)
    {
        _logger = logger;
    }

    private async Task InitializeAsync()
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_playwright != null) return;

            _playwright = await Playwright.CreateAsync();
            _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = true,
                Args = new[] { "--no-sandbox", "--disable-blink-features=AutomationControlled", "--disable-dev-shm-usage" }
            });
        }
        finally { _semaphore.Release(); }
    }

    public Task<JsonDocument> GetTeamDataAsync(int teamId) =>
        CaptureApiResponseAsync(
            $"https://www.fotmob.com/teams/{teamId}/overview",
            "/api/data/teams",
            "id",
            teamId.ToString());

    public Task<JsonDocument> GetMatchDetailDataAsync(int matchId) =>
        CaptureApiResponseAsync(
            $"https://www.fotmob.com/match/{matchId}",
            "/api/data/matchDetails",
            "matchId",
            matchId.ToString());

    private async Task<JsonDocument> CaptureApiResponseAsync(
        string pageUrl,
        string apiPath,
        string queryName,
        string queryValue)
    {
        await InitializeAsync();
        await _semaphore.WaitAsync();
        try
        {
            await using var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
            {
                UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/134.0.0.0 Safari/537.36",
                ViewportSize = new ViewportSize { Width = 1920, Height = 1080 }
            });

            var page = await context.NewPageAsync();
            var apiUrls = new List<string>();
            page.Response += (_, response) => RecordApiResponse(response, apiUrls);

            return await CaptureResponseAsync(page, pageUrl, apiPath, queryName, queryValue, apiUrls);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private async Task<JsonDocument> CaptureResponseAsync(
        IPage page,
        string pageUrl,
        string apiPath,
        string queryName,
        string queryValue,
        List<string> apiUrls)
    {
        IResponse response;
        try
        {
            response = await page.RunAndWaitForResponseAsync(
                () => page.GotoAsync(pageUrl, new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded,
                    Timeout = 30000
                }),
                candidate => IsMatchingResponse(candidate, apiPath, queryName, queryValue),
                new PageRunAndWaitForResponseOptions { Timeout = 30000 });
        }
        catch (Exception ex)
        {
            throw CreateCaptureException(pageUrl, apiUrls, ex);
        }

        if (response.Status != 200)
            throw CreateCaptureException(pageUrl, apiUrls, null, response.Status);

        return JsonDocument.Parse(await response.TextAsync());
    }

    private static bool IsMatchingResponse(
        IResponse response,
        string apiPath,
        string queryName,
        string queryValue)
    {
        return Uri.TryCreate(response.Url, UriKind.Absolute, out var uri) &&
            uri.AbsolutePath.Equals(apiPath, StringComparison.Ordinal) &&
            HasQueryParameter(uri, queryName, queryValue);
    }

    private static bool HasQueryParameter(Uri uri, string name, string expectedValue)
    {
        foreach (var parameter in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = parameter.IndexOf('=');
            if (separator >= 0 &&
                Uri.UnescapeDataString(parameter[..separator]) == name &&
                Uri.UnescapeDataString(parameter[(separator + 1)..]) == expectedValue)
                return true;
        }

        return false;
    }

    private void RecordApiResponse(IResponse response, List<string> apiUrls)
    {
        if (Uri.TryCreate(response.Url, UriKind.Absolute, out var uri) &&
            uri.AbsolutePath.StartsWith("/api/data/", StringComparison.Ordinal))
        {
            apiUrls.Add(response.Url);
            _logger.LogDebug("Observed FotMob API response: {Url}", response.Url);
        }
    }

    private InvalidOperationException CreateCaptureException(
        string pageUrl,
        List<string> apiUrls,
        Exception? innerException,
        int? status = null)
    {
        var observedUrls = apiUrls.Count == 0 ? "(none)" : string.Join(", ", apiUrls);
        var failure = status.HasValue
            ? $"The matching API response returned HTTP {status.Value}."
            : "No matching API response was captured.";

        _logger.LogDebug("FotMob API response URLs for page {PageUrl}: {ApiUrls}", pageUrl, observedUrls);
        return new InvalidOperationException(
            $"{failure} Page URL: {pageUrl}. /api/data/* URLs observed: [{observedUrls}].",
            innerException);
    }

    public async Task<PlayerRaw?> GetPlayerDetailAsync(long playerId)
    {
        await InitializeAsync();

        await using var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/134.0.0.0 Safari/537.36",
            ViewportSize = new ViewportSize { Width = 1920, Height = 1080 }
        });

        var page = await context.NewPageAsync();
        var apiUrls = new List<string>();
        page.Response += (_, response) => RecordApiResponse(response, apiUrls);

        try
        {
            var url = $"https://www.fotmob.com/players/{playerId}";
            _logger.LogInformation("🌐 Loading player page: {Url}", url);

            IResponse? apiResponse = null;
            try
            {
                apiResponse = await page.RunAndWaitForResponseAsync(
                    () => page.GotoAsync(url, new PageGotoOptions
                    {
                        WaitUntil = WaitUntilState.DOMContentLoaded,
                        Timeout = 30000
                    }),
                    response => IsMatchingResponse(
                        response,
                        "/api/data/playerData",
                        "id",
                        playerId.ToString()) && response.Status == 200,
                    new PageRunAndWaitForResponseOptions { Timeout = 15000 });
            }
            catch (PlaywrightException ex)
            {
                _logger.LogDebug(ex, "Player API response was not captured for {PlayerId}", playerId);
            }

            if (apiResponse is not null)
            {
                try
                {
                    var playerRaw = JsonSerializer.Deserialize<PlayerRaw>(
                        await apiResponse.TextAsync(),
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (playerRaw?.Id == playerId)
                    {
                        _logger.LogInformation("Successfully extracted player {PlayerId} from player API response", playerId);
                        return playerRaw;
                    }

                    _logger.LogWarning(
                        "Player API response id did not match {PlayerId}; received {ReceivedId}, falling back to __NEXT_DATA__",
                        playerId,
                        playerRaw?.Id);
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Could not deserialize player API response for {PlayerId}; falling back to __NEXT_DATA__", playerId);
                }
            }

            await Task.Delay(5000); // Đợi hydrate __NEXT_DATA__

            var html = await page.ContentAsync();

            // Extract __NEXT_DATA__
            var match = Regex.Match(html,
                @"<script id=""__NEXT_DATA__"" type=""application/json"">(.*?)</script>",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);

            if (match.Success)
            {
                try
                {
                    var jsonContent = match.Groups[1].Value;
                    var nextData = JsonSerializer.Deserialize<JsonElement>(jsonContent);
                    var playerJson = ExtractPlayerFromNextData(nextData, playerId);

                    if (playerJson.HasValue)
                    {
                        var playerRaw = JsonSerializer.Deserialize<PlayerRaw>(playerJson.Value.GetRawText(),
                            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                        if (playerRaw is not null)
                        {
                            _logger.LogInformation("Successfully extracted player {PlayerId} from __NEXT_DATA__", playerId);
                            return playerRaw;
                        }
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Could not deserialize __NEXT_DATA__ for player {PlayerId}", playerId);
                }
            }

            var title = await page.TitleAsync();
            _logger.LogWarning(
                "Could not capture player {PlayerId}. Page title: {Title}; HTML length: {HtmlLength}; /api/data/* URLs observed: [{ApiUrls}]",
                playerId,
                title,
                html.Length,
                string.Join(", ", apiUrls));
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lấy player {PlayerId} qua __NEXT_DATA__", playerId);
            return null;
        }
    }

    private JsonElement? ExtractPlayerFromNextData(JsonElement nextData, long playerId)
    {
        try
        {
            // Path 1: props.pageProps.data
            if (nextData.TryGetProperty("props", out var props) &&
                props.TryGetProperty("pageProps", out var pageProps))
            {
                if (pageProps.TryGetProperty("data", out var data) &&
                    data.TryGetProperty("id", out var id) &&
                    id.TryGetInt64(out var idValue) &&
                    idValue == playerId)
                {
                    return data;
                }

                // Path 2: fallback
                if (pageProps.TryGetProperty("fallback", out var fallback))
                {
                    var key = $"player:{playerId}";
                    if (fallback.TryGetProperty(key, out var playerData))
                        return playerData;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error extracting player from NextData");
        }

        return null;
    }

    public async ValueTask DisposeAsync()
    {
        await _semaphore.WaitAsync();
        try
        {
            if (_browser != null)
            {
                await _browser.CloseAsync();
                _browser = null;
            }
            _playwright?.Dispose();
        }
        finally
        {
            _semaphore.Release();
        }
    }
}