using BatteryHistory.Contracts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private void BuildApplications()
    {
        const int pageSize = 32;
        var period = PeriodPicker(8);
        var category = Picker(T("AppCategory"), new[] { T("AllCategories") }.Concat(
            Enum.GetValues<ApplicationCategory>().Select(value => ViewModel.EnumText(value))));
        var sort = Picker(T("Sort"), Enum.GetValues<ApplicationSort>().Select(value => ViewModel.EnumText(value)));
        var search = new TextBox { Header = T("Search"), PlaceholderText = T("AppSearch"), MaxLength = 120 };
        var (custom, from, until) = CustomDates();
        var list = new ListView { MaxHeight = 440, SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true };
        var label = Text("");
        var work = _pageWork!.Token;
        var page = 0;
        var range = HistoryWindow.Resolve(8, DateTimeOffset.UtcNow, ViewModel.Catalog);
        var rows = Array.Empty<ApplicationSummary>();
        var back = new Button { Content = T("Previous"), IsEnabled = false };
        var next = new Button { Content = T("Next"), IsEnabled = false };

        async Task Load(CancellationToken token)
        {
            if (period.SelectedIndex == 14 && ViewModel.Catalog is null)
                await ViewModel.RefreshCatalogAsync(token);
            token.ThrowIfCancellationRequested();
            if (!ReadWindow(period, from, until, out var dates))
                return;
            var filter = new ApplicationFilter(string.IsNullOrWhiteSpace(search.Text) ? null : search.Text.Trim(),
                category.SelectedIndex <= 0 ? null : (ApplicationCategory)(category.SelectedIndex - 1),
                (ApplicationSort)Math.Max(sort.SelectedIndex, 0), page);
            var response = await ReadApplicationsAsync(dates, filter, pageSize, token);
            token.ThrowIfCancellationRequested();
            range = dates;
            rows = response.Items;
            list.ItemsSource = rows.Select((item, index) => new ApplicationListRow(index, ApplicationLine(item))).ToArray();
            label.Text = rows.Length > 0 ? ViewModel.Format("Page", page + 1) : T("NoAppData");
            back.IsEnabled = page > 0;
            next.IsEnabled = response.HasNext;
        }

        back.Click += async (_, _) => { page = Math.Max(0, page - 1); await QueryAsync(Load, work); };
        next.Click += async (_, _) => { page++; await QueryAsync(Load, work); };
        list.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is ApplicationListRow item && item.Index < rows.Length)
                OpenApplication(rows[item.Index], range);
        };
        period.SelectionChanged += (_, _) => custom.Visibility = period.SelectedIndex == 15 ? Visibility.Visible : Visibility.Collapsed;

        PageContent.Children.Add(Text(T("AppEnergyUnavailable"), secondary: true));
        PageContent.Children.Add(Wrap(period, category, sort, search));
        PageContent.Children.Add(custom);
        PageContent.Children.Add(Wrap(Button(T("ApplyFilters"), async (_, _) => { page = 0; await QueryAsync(Load, work); }),
            Button(T("ManageTelemetry"), (_, _) => GoTo("DeviceSettings"))));
        PageContent.Children.Add(list);
        PageContent.Children.Add(Wrap(back, label, next));
        if (!_smokeTest)
            _ = QueryAsync(Load, work);
    }

    private Task<ApplicationPage> ReadApplicationsAsync(HistoryWindow range, ApplicationFilter filter, int limit,
        CancellationToken token) => ViewModel.RequestAsync<ApplicationPage>(new(CollectorProtocol.Version,
            CollectorOperation.Applications, range.Start, range.End, limit, Applications: filter), token);

    private string ApplicationLine(ApplicationSummary item) => ViewModel.Format("AppLine", item.Executable,
        item.CustomCategory ?? ViewModel.EnumText(item.Category), Duration(item.RunningSeconds), Duration(item.ForegroundSeconds),
        N(item.MeanCpu, "%"), N(item.MeanGpu, "%"), N(item.MaximumRamMiB, "MiB"));

    private void OpenApplication(ApplicationSummary item, HistoryWindow range)
    {
        _pageWork?.Cancel();
        _pageWork?.Dispose();
        _pageWork = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        var work = _pageWork.Token;
        _renderLive = null;
        _refreshVisible = null;
        ViewModel.PageTitle = item.Executable;
        PageContent.Children.Clear();
        PageScroll.ChangeView(null, 0, null, disableAnimation: true);
        PageContent.Children.Add(Button(T("Back"), (_, _) => GoTo("Applications", force: true)));
        PageContent.Children.Add(Panel(Section(T("AppActivity"), Text(ApplicationLine(item)), Text(T("AppEnergyUnavailable"), secondary: true),
            Cards((T("PeakCpu"), N(item.PeakCpu, "%")), (T("PeakGpu"), N(item.PeakGpu, "%")),
                (T("PeakVram"), N(item.MaximumVramMiB, "MiB")), (T("AppIoRead"), N(item.ReadKiB, "KiB")),
                (T("AppIoWrite"), N(item.WrittenKiB, "KiB")), (T("ProcessCount"), N(item.ProcessCount))))));
        var category = Picker(T("AppCategory"), Enum.GetValues<ApplicationCategory>().Select(value => ViewModel.EnumText(value)),
            (int)item.Category);
        var custom = new TextBox { Header = T("CustomCategory"), Text = item.CustomCategory ?? "", MaxLength = 80 };
        PageContent.Children.Add(Panel(Section(T("AppClassification"), Wrap(category, custom),
            Button(T("Save"), async (_, _) => await QueryAsync(async token =>
            {
                var classification = new ApplicationClassification(item.Id, (ApplicationCategory)category.SelectedIndex, custom.Text);
                var updated = await ViewModel.RequestAsync<bool>(new(CollectorProtocol.Version, CollectorOperation.ClassifyApplication,
                    Classification: classification), token);
                Notice(updated ? InfoBarSeverity.Success : InfoBarSeverity.Warning, T(updated ? "Saved" : "NoAppData"));
            }, work)))));

        _ = QueryAsync(async token =>
        {
            var detail = await ViewModel.RequestAsync<ApplicationDetails>(new(CollectorProtocol.Version,
                CollectorOperation.ApplicationDetails, range.Start, range.End, ApplicationId: item.Id), token);
            token.ThrowIfCancellationRequested();
            foreach (var metric in new[] { HardwareMetric.CpuUsage, HardwareMetric.GpuUsage })
            {
                var chart = new HistoryChart { Height = 265 };
                var points = detail.Activity.Select(activity =>
                {
                    var value = metric == HardwareMetric.CpuUsage ? activity.CpuPercent : activity.GpuPercent;
                    return value is double number ? new HistoryPoint(activity.At, activity.At, number, number, number, 1, false,
                        activity.RunningSeconds) : null;
                }).OfType<HistoryPoint>().ToArray();
                PageContent.Children.Add(Panel(chart));
                chart.UpdateHardware(ViewModel, metric, range, new(points, []));
            }
            var processRows = detail.Processes.Select(process => ViewModel.Format("ProcessLine", process.Pid, process.Executable,
                Date(process.StartedAt), Date(process.EndedAt), Date(process.LastSeen), Duration(process.ForegroundSeconds))).ToArray();
            PageContent.Children.Add(Section(T("Processes"), new ListView
            {
                ItemsSource = processRows, SelectionMode = ListViewSelectionMode.None, MaxHeight = 420
            }));
        }, work);
    }

    private async Task DeleteApplicationHistoryAsync(CancellationToken work)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = ThemeRoot.XamlRoot, Title = T("DeleteAppHistory"), Content = T("DeleteAppHistoryBody"),
            PrimaryButtonText = T("Delete"), CloseButtonText = T("Cancel"), DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || work.IsCancellationRequested)
            return;
        await QueryAsync(async token =>
        {
            await ViewModel.RequestAsync<bool>(new(CollectorProtocol.Version, CollectorOperation.DeleteApplicationHistory), token);
            token.ThrowIfCancellationRequested();
            _tray?.PreferencesChanged();
            GoTo("DeviceSettings", force: true);
            Notice(InfoBarSeverity.Success, T("AppHistoryDeleted"));
        }, work);
    }

    private sealed record ApplicationListRow(int Index, string Description)
    {
        public override string ToString() => Description;
    }
}
