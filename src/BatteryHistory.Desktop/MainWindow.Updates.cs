using System.Net.Http;
using BatteryHistory.Application;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private static readonly GitHubUpdateChecker UpdateChecker = new(new HttpClient(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    }) { MaxResponseContentBufferSize = 2 * 1024 * 1024 });

    private void AddUpdateSettings(CancellationToken pageToken)
    {
        var status = Text("", secondary: true);
        status.Visibility = Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        var releases = new HyperlinkButton { Content = T("OpenGitHubReleases"), NavigateUri = GitHubUpdateChecker.ReleasesPage };
        var check = Button(T("CheckForUpdates"), async (sender, _) =>
        {
            var trigger = (Button)sender;
            trigger.IsEnabled = false;
            status.Visibility = Visibility.Visible;
            status.Text = T("UpdateChecking");
            try
            {
                var result = await UpdateChecker.CheckAsync(InstalledVersion(), pageToken);
                pageToken.ThrowIfCancellationRequested();
                status.Text = result.Status switch
                {
                    UpdateStatus.Available => ViewModel.Format("UpdateAvailable", result.Version),
                    UpdateStatus.Current => T("UpdateCurrent"),
                    UpdateStatus.RateLimited => T("UpdateRateLimited"),
                    _ => T("UpdateCheckFailed")
                };
                releases.NavigateUri = result.ReleasePage ?? GitHubUpdateChecker.ReleasesPage;
                releases.Content = T(result.ReleasePage is null ? "OpenGitHubReleases" : "OpenUpdateRelease");
            }
            catch (OperationCanceledException) when (pageToken.IsCancellationRequested) { }
            finally { trigger.IsEnabled = true; }
        });
        PageContent.Children.Add(Panel(Section(T("Updates"), Text(VersionLabel()), check, status, releases)));
    }
}
