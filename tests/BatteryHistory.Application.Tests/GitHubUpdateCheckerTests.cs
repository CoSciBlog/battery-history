using System.Net;
using System.Text;
using System.Text.Json;
using BatteryHistory.Application;

namespace BatteryHistory.Application.Tests;

public sealed class GitHubUpdateCheckerTests
{
    [Fact]
    public async Task SelectsHighestPublishedVersionAcrossPagesForAnAlphaInstallation()
    {
        var firstPage = Enumerable.Repeat(Release("v0.1.0-alpha.8", prerelease: true), 30);
        var secondPage = new[]
        {
            Release("v0.1.0-alpha.10", prerelease: true),
            Release("v9.0.0", draft: true),
            Release("v8.0.0+invalid metadata"),
            Release("preview"),
            Release("v0.1.0-alpha.9", prerelease: true)
        };
        using var client = Client(request =>
        {
            Assert.Equal("api.github.com", request.RequestUri!.Host);
            Assert.Equal("/repos/CoSciBlog/battery-history/releases", request.RequestUri.AbsolutePath);
            Assert.Null(request.Headers.Authorization);
            return JsonResponse(request.RequestUri.Query.EndsWith("page=1", StringComparison.Ordinal) ? firstPage : secondPage);
        });

        var check = await new GitHubUpdateChecker(client).CheckAsync("0.1.0-alpha.9+build",
            TestContext.Current.CancellationToken);

        Assert.Equal(UpdateStatus.Available, check.Status);
        Assert.Equal("0.1.0-alpha.10", check.Version);
        Assert.Equal("https://github.com/CoSciBlog/battery-history/releases/tag/v0.1.0-alpha.10", check.ReleasePage?.AbsoluteUri);
    }

    [Theory]
    [InlineData("0.1.0", "v0.2.0-alpha.1", UpdateStatus.Current)]
    [InlineData("0.1.0-rc.2", "v0.1.0-rc.10", UpdateStatus.Available)]
    public async Task StableInstallationsIgnorePrereleasesAndStableOutranksItsOwnPrerelease(string installed, string preview,
        UpdateStatus expected)
    {
        using var client = Client(request =>
        {
            Assert.Null(request.Headers.Authorization);
            return JsonResponse([Release("v0.1.0"), Release(preview, prerelease: true)]);
        });

        var check = await new GitHubUpdateChecker(client).CheckAsync(installed, TestContext.Current.CancellationToken);

        Assert.Equal(expected, check.Status);
        Assert.Equal(expected == UpdateStatus.Available ? "0.1.0" : null, check.Version);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, UpdateStatus.Unavailable)]
    [InlineData(HttpStatusCode.Unauthorized, UpdateStatus.Unavailable)]
    [InlineData(HttpStatusCode.TooManyRequests, UpdateStatus.RateLimited)]
    [InlineData(HttpStatusCode.ServiceUnavailable, UpdateStatus.Unavailable)]
    public async Task ReportsNetworkResponsesWithoutTreatingThemAsUpToDate(HttpStatusCode status, UpdateStatus expected)
    {
        using var client = Client(_ => new HttpResponseMessage(status));

        var check = await new GitHubUpdateChecker(client).CheckAsync("0.1.0-alpha.12", TestContext.Current.CancellationToken);

        Assert.Equal(expected, check.Status);
        Assert.Null(check.ReleasePage);
    }

    private static HttpClient Client(Func<HttpRequestMessage, HttpResponseMessage> respond) => new(new Handler(respond));

    private static object Release(string tag, bool prerelease = false, bool draft = false) => new { tag_name = tag, prerelease, draft };

    private static HttpResponseMessage JsonResponse(IEnumerable<object> releases) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(releases), Encoding.UTF8, "application/json")
    };

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(respond(request));
        }
    }
}
