using System.Xml;
using BatteryHistory.Application;
using BatteryHistory.Contracts;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using global::Windows.ApplicationModel.DataTransfer;
using global::Windows.Storage.Pickers;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private void BuildLocalApiSettings()
    {
        LocalApiConfiguration config;
        try { config = LocalApiConfiguration.Read(_companions.ApiConfigPath); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
        {
            config = new();
            Notice(InfoBarSeverity.Warning, T("InvalidSettings"));
        }

        var work = _pageWork!.Token;
        var enabled = new CheckBox { Content = T("ApiEnable"), IsChecked = config.Enabled };
        var apps = new CheckBox { Content = T("ApiApplications"), IsChecked = config.AllowApplications };
        var port = Numeric("ApiPort", config.Port, 1024, 65535);
        var status = Text(T(_companions.ApiStatus), secondary: true);
        var credential = new TextBox { Header = T("ApiNewCredential"), IsReadOnly = true, Visibility = Visibility.Collapsed };
        var copy = Button(T("ApiCopyCredential"), (_, _) =>
        {
            var data = new DataPackage();
            data.SetText(credential.Text);
            Clipboard.SetContent(data);
        });
        copy.Visibility = Visibility.Collapsed;

        Task SaveAsync(bool rotate) => QueryAsync(async token =>
        {
            if (!double.IsFinite(port.Value) || port.Value != Math.Truncate(port.Value) || port.Value is < 1024 or > 65535)
            {
                Notice(InfoBarSeverity.Warning, T("InvalidSettings"));
                return;
            }
            var issue = rotate || enabled.IsChecked == true && config.TokenHash is null;
            var (secret, hash) = issue ? LocalApiConfiguration.NewCredential() : ("", config.TokenHash);
            var update = new LocalApiConfiguration(enabled.IsChecked == true, Integer(port), apps.IsChecked == true, hash);
            update.Save(_companions.ApiConfigPath);
            config = update;
            _companions.ApplyApi(config);
            if (issue)
            {
                credential.Text = secret;
                credential.Visibility = Visibility.Visible;
                copy.Visibility = Visibility.Visible;
            }
            status.Text = T(_companions.ApiStatus);
            for (var attempt = 0; attempt < 20 && _companions.ApiStatus == "ApiStarting"; attempt++)
                await Task.Delay(150, token);
            status.Text = T(_companions.ApiStatus);
            Notice(_companions.ApiStatus == "ApiUnavailable" ? InfoBarSeverity.Warning : InfoBarSeverity.Success,
                T(_companions.ApiStatus == "ApiUnavailable" ? "ApiUnavailable" : "Saved"));
        }, work);

        PageContent.Children.Add(Button(T("Back"), (_, _) => BuildPage("Settings")));
        PageContent.Children.Add(Text(T("ApiHelp"), secondary: true));
        PageContent.Children.Add(Panel(Section(T("LocalApiSettings"), enabled, port, apps, status,
            Wrap(Button(T("Save"), async (_, _) => await SaveAsync(false)), Button(T("ApiRotate"), async (_, _) => await SaveAsync(true))),
            credential, copy)));
        _refreshVisible = _ =>
        {
            status.Text = T(_companions.ApiStatus);
            return Task.CompletedTask;
        };
    }

    private void BuildReportsAndBackups()
    {
        var work = _pageWork!.Token;
        ParsedBatteryReport? pending = null;
        var reportStatus = Text(T("ReportSelectHelp"), secondary: true);
        var preview = new ListView { MaxHeight = 250, SelectionMode = ListViewSelectionMode.None };
        var archive = new ListView { MaxHeight = 220, SelectionMode = ListViewSelectionMode.Single };
        var savedRows = new ListView { MaxHeight = 220, SelectionMode = ListViewSelectionMode.None };
        var backups = new ListView { MaxHeight = 220, SelectionMode = ListViewSelectionMode.Single };
        var page = 0;
        var commit = Button(T("ReportImport"), async (sender, _) => await QueryAsync(async token =>
        {
            if (pending is not { } parsed)
                return;
            var trigger = (Button)sender;
            trigger.IsEnabled = false;
            ImportOutcome result;
            try { result = await ImportReportAsync(parsed, token); }
            finally { trigger.IsEnabled = true; }
            pending = null;
            trigger.IsEnabled = false;
            preview.ItemsSource = null;
            reportStatus.Text = ViewModel.Format("ReportStored", result.Rows, Date(result.Imported));
            await LoadReportsAsync(token);
            Notice(InfoBarSeverity.Success, T(result.Duplicate ? "ReportDuplicate" : "ReportImported"));
        }, work));
        commit.IsEnabled = false;

        async Task LoadReportsAsync(CancellationToken token)
        {
            var list = await ViewModel.RequestAsync<ImportedReport[]>(new(CollectorProtocol.Version, CollectorOperation.ImportedReports), token);
            archive.ItemsSource = list.Select(item => new ReportChoice(item, ViewModel.Format("ReportArchiveLine", Date(item.Imported),
                item.Header.Generated is { } generated ? Date(generated) : T("Unknown"), item.Header.Rows))).ToArray();
        }

        async Task ReadSavedRowsAsync(CancellationToken token)
        {
            if (archive.SelectedItem is not ReportChoice item)
                return;
            const int size = 40;
            page = Math.Clamp(page, 0, Math.Max(0, (item.Report.Header.Rows - 1) / size));
            var list = await ViewModel.RequestAsync<ReportReading[]>(new(CollectorProtocol.Version, CollectorOperation.ImportedReportRows,
                Limit: size, SessionId: item.Report.Id, Offset: page * size), token);
            savedRows.ItemsSource = list.Select(FormatReportRow).ToArray();
        }

        async Task LoadBackupsAsync(CancellationToken token)
        {
            var list = await ViewModel.RequestAsync<DatabaseBackup[]>(new(CollectorProtocol.Version, CollectorOperation.ListBackups), token);
            backups.ItemsSource = list.Select(item => new BackupChoice(item, ViewModel.Format("BackupLine", Date(item.SavedAt),
                N(item.Bytes / 1024d, "KiB")))).ToArray();
        }

        archive.SelectionChanged += async (_, _) =>
        {
            page = 0;
            if (archive.SelectedItem is not null)
                await QueryAsync(ReadSavedRowsAsync, work);
            else
                savedRows.ItemsSource = null;
        };
        PageContent.Children.Add(Button(T("Back"), (_, _) => BuildPage("Settings")));
        PageContent.Children.Add(Panel(Section(T("ReportSection"), reportStatus,
            Wrap(Button(T("ReportSelect"), async (_, _) => await QueryAsync(async token =>
            {
                var picker = new FileOpenPicker();
                WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
                picker.FileTypeFilter.Add(".xml");
                var selected = await picker.PickSingleFileAsync();
                token.ThrowIfCancellationRequested();
                if (selected is null)
                    return;
                pending = null;
                commit.IsEnabled = false;
                preview.ItemsSource = null;
                try
                {
                    pending = await Task.Run(() =>
                    {
                        using var stream = File.OpenRead(selected.Path);
                        return BatteryReportParser.Parse(stream);
                    }, token);
                }
                catch (Exception exception) when (exception is XmlException or InvalidDataException)
                {
                    reportStatus.Text = T("ReportInvalid");
                    return;
                }
                token.ThrowIfCancellationRequested();
                reportStatus.Text = ViewModel.Format("ReportPreview", pending.Header.Batteries.Length, pending.Header.Rows,
                    pending.Header.Skipped, pending.Header.Generated is { } generated ? Date(generated) : T("Unknown"));
                preview.ItemsSource = pending.Header.Batteries.Select(battery => ViewModel.Format("ReportBatteryLine",
                    battery.Manufacturer ?? T("Unknown"), battery.Chemistry ?? T("Unknown"),
                    N(battery.DesignWh, "Wh"), N(battery.FullWh, "Wh"), N(battery.Cycles, "")))
                    .Concat(pending.Readings.Take(24).Select(FormatReportRow)).ToArray();
                commit.IsEnabled = true;
            }, work)), commit),
            preview)));
        PageContent.Children.Add(Panel(Section(T("ReportArchive"), Text(T("ReportArchiveHelp"), secondary: true),
            Button(T("Refresh"), async (_, _) => await QueryAsync(LoadReportsAsync, work)), archive,
            Wrap(Button(T("Previous"), async (_, _) => { page--; await QueryAsync(ReadSavedRowsAsync, work); }),
                Button(T("Next"), async (_, _) => { page++; await QueryAsync(ReadSavedRowsAsync, work); })), savedRows)));
        PageContent.Children.Add(Panel(Section(T("BackupSection"),
            Text(T(_companions.Paths.PortableRoot is null ? "BackupHelp" : "PortableBackupHelp"), secondary: true),
            Wrap(Button(T("BackupCreate"), async (_, _) => await QueryAsync(async token =>
            {
                var saved = await ViewModel.RequestAsync<DatabaseBackup>(new(CollectorProtocol.Version, CollectorOperation.CreateBackup), token);
                await LoadBackupsAsync(token);
                Notice(InfoBarSeverity.Success, T("Saved"), saved.Name);
            }, work)), Button(T("Refresh"), async (_, _) => await QueryAsync(LoadBackupsAsync, work))), backups,
            Button(T("BackupRestoreCopy"), async (_, _) => await QueryAsync(async token =>
            {
                if (backups.SelectedItem is not BackupChoice selected)
                    return;
                var restored = await ViewModel.RequestAsync<DatabaseBackup>(new(CollectorProtocol.Version, CollectorOperation.RestoreBackup,
                    Backup: selected.Backup.Name), token);
                Notice(InfoBarSeverity.Success, T("BackupRestored"), restored.Name);
            }, work)))));
        if (!_smokeTest)
            _ = QueryAsync(async token => { await LoadReportsAsync(token); await LoadBackupsAsync(token); }, work);
    }

    private async Task<ImportOutcome> ImportReportAsync(ParsedBatteryReport report, CancellationToken token)
    {
        var id = await ViewModel.RequestAsync<Guid>(new(CollectorProtocol.Version, CollectorOperation.BeginReportImport,
            ReportHeader: report.Header), token);
        var offset = 0;
        foreach (var rows in report.Readings.Chunk(128))
        {
            await ViewModel.RequestAsync<bool>(new(CollectorProtocol.Version, CollectorOperation.AppendReportImport,
                Import: new(id, offset, rows)), token);
            offset += rows.Length;
        }
        return await ViewModel.RequestAsync<ImportOutcome>(new(CollectorProtocol.Version, CollectorOperation.CommitReportImport,
            SessionId: id), token);
    }

    private string FormatReportRow(ReportReading row) => ViewModel.Format("ReportRow",
        ViewModel.EnumText(row.Kind), row.Start is { } from ? Date(from) : T("Unknown"),
        N(row.FullWh, "Wh"), N(row.StartWh, "Wh"), N(row.EndWh, "Wh"), Duration(row.EstimatedActiveSeconds));

    private sealed record ReportChoice(ImportedReport Report, string Caption)
    {
        public override string ToString() => Caption;
    }

    private sealed record BackupChoice(DatabaseBackup Backup, string Caption)
    {
        public override string ToString() => Caption;
    }
}
