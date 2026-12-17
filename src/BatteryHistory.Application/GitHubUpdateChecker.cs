using System.Globalization;
using System.Net;
using System.Text.Json;

namespace BatteryHistory.Application;

public enum UpdateStatus { Available, Current, RateLimited, Unavailable }

public sealed record UpdateCheckResult(UpdateStatus Status, string? Version = null, Uri? ReleasePage = null);

public sealed class GitHubUpdateChecker(HttpClient client)
{
    private const int PageSize = 30;
    public static Uri ReleasesPage { get; } = new("https://github.com/CoSciBlog/battery-history/releases");

    public async Task<UpdateCheckResult> CheckAsync(string? installedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!ReleaseVersion.TryParse(installedVersion, out var installed))
            return new(UpdateStatus.Unavailable);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var token = timeout.Token;
        try
        {
            ReleaseVersion? newest = null;
            string? newestTag = null;
            for (var page = 1; ; page++)
            {
                var query = string.Create(CultureInfo.InvariantCulture,
                    $"https://api.github.com/repos/CoSciBlog/battery-history/releases?per_page={PageSize}&page={page}");
                using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(query));
                request.Headers.UserAgent.ParseAdd("BatteryHistory");
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                request.Headers.Add("X-GitHub-Api-Version", "2026-03-10");
                using var response = await client.SendAsync(request, token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                    return new(FailureStatus(response));

                await using var content = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                using var document = await JsonDocument.ParseAsync(content, cancellationToken: token).ConfigureAwait(false);
                var releases = document.RootElement;
                if (releases.ValueKind != JsonValueKind.Array)
                    return new(UpdateStatus.Unavailable);

                foreach (var release in releases.EnumerateArray())
                {
                    if (release.ValueKind != JsonValueKind.Object ||
                        !release.TryGetProperty("draft", out var draft) || draft.ValueKind != JsonValueKind.False ||
                        !release.TryGetProperty("prerelease", out var preview) ||
                        preview.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                        !release.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String ||
                        !ReleaseVersion.TryParse(tag.GetString(), out var version) ||
                        !installed.IsPrerelease && (version.IsPrerelease || preview.GetBoolean()))
                        continue;

                    if (newest is null || version.CompareTo(newest.Value) > 0)
                    {
                        newest = version;
                        newestTag = tag.GetString();
                    }
                }

                if (releases.GetArrayLength() < PageSize)
                    break;
            }

            if (newest is null || newestTag is null)
                return new(UpdateStatus.Unavailable);
            return newest.Value.CompareTo(installed) > 0
                ? new(UpdateStatus.Available, newestTag.TrimStart('v'), new Uri($"{ReleasesPage}/tag/{Uri.EscapeDataString(newestTag)}"))
                : new(UpdateStatus.Current);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(UpdateStatus.Unavailable);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or IOException)
        {
            return new(UpdateStatus.Unavailable);
        }
    }

    private static UpdateStatus FailureStatus(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.TooManyRequests ||
            response.StatusCode == HttpStatusCode.Forbidden &&
            (response.Headers.RetryAfter is not null ||
             response.Headers.TryGetValues("X-RateLimit-Remaining", out var remaining) && remaining.Contains("0")))
            return UpdateStatus.RateLimited;
        return UpdateStatus.Unavailable;
    }

    private readonly record struct ReleaseVersion(Version Number, string[] Identifiers) : IComparable<ReleaseVersion>
    {
        internal bool IsPrerelease => Identifiers.Length != 0;

        internal static bool TryParse(string? text, out ReleaseVersion version)
        {
            version = default;
            if (string.IsNullOrEmpty(text) || text.Length > 128)
                return false;
            var tag = text.StartsWith('v') ? text[1..] : text;
            var metadata = tag.Split('+', 2);
            var parts = metadata[0].Split('-', 2);
            if (!Version.TryParse(parts[0], out var number) || number.Build < 0 ||
                number.Revision >= 0 || number.ToString(3) != parts[0] ||
                metadata.Length == 2 && !metadata[1].Split('.').All(ValidIdentifier))
                return false;
            var identifiers = parts.Length == 2 ? parts[1].Split('.') : [];
            if (identifiers.Any(identifier => !ValidIdentifier(identifier) ||
                identifier.Length > 1 && identifier[0] == '0' && Numeric(identifier)))
                return false;
            version = new(number, identifiers);
            return true;
        }

        public int CompareTo(ReleaseVersion other)
        {
            var comparison = Number.CompareTo(other.Number);
            if (comparison != 0)
                return comparison;
            if (IsPrerelease != other.IsPrerelease)
                return IsPrerelease ? -1 : 1;
            for (var index = 0; index < Math.Min(Identifiers.Length, other.Identifiers.Length); index++)
            {
                var left = Identifiers[index];
                var right = other.Identifiers[index];
                var leftNumeric = Numeric(left);
                var rightNumeric = Numeric(right);
                if (leftNumeric != rightNumeric)
                    return leftNumeric ? -1 : 1;
                if (leftNumeric && left.Length != right.Length)
                    return left.Length.CompareTo(right.Length);
                comparison = string.CompareOrdinal(left, right);
                if (comparison != 0)
                    return comparison;
            }
            return Identifiers.Length.CompareTo(other.Identifiers.Length);
        }

        private static bool Numeric(string value) => value.All(char.IsAsciiDigit);

        private static bool ValidIdentifier(string value) =>
            value.Length > 0 && value.All(character => char.IsAsciiLetterOrDigit(character) || character == '-');
    }
}
