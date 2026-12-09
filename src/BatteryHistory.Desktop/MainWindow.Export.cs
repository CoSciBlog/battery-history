using System.Runtime.InteropServices;
using System.Text;
using BatteryHistory.Contracts;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace BatteryHistory.Desktop;

public sealed partial class MainWindow
{
    private DropDownButton HistoryExportMenu(ComboBox period, TextBox start, TextBox end, CancellationToken pageToken)
    {
        var all = new MenuFlyoutItem { Text = T("ExportAllHistory") };
        all.Click += async (_, _) => await SaveHistoryExportAsync(new(CollectorProtocol.Version), pageToken);

        var range = new MenuFlyoutItem { Text = T("ExportSelectedPeriod") };
        range.Click += async (_, _) =>
        {
            if (period.SelectedIndex == 14)
                await SaveHistoryExportAsync(new(CollectorProtocol.Version), pageToken);
            else if (ReadWindow(period, start, end, out var dates))
                await SaveHistoryExportAsync(new(CollectorProtocol.Version, dates.Start, dates.End), pageToken);
        };

        return new() { Content = T("ExportHistory"), Flyout = new MenuFlyout { Items = { all, range } } };
    }

    private Task SaveHistoryExportAsync(HistoryExportRequest request, CancellationToken pageToken) => QueryAsync(async token =>
    {
        var name = request.SessionId is not null ? "battery-session" : "battery-history";
        var picker = new FileSavePicker(AppWindow.Id)
        {
            SuggestedFileName = FormattableString.Invariant($"{name}-{DateTimeOffset.Now:yyyyMMdd-HHmmss}"),
            DefaultFileExtension = ".csv"
        };
        picker.FileTypeChoices.Add("CSV", [".csv"]);
        PickFileResult? selected;
        try { selected = await picker.PickSaveFileAsync(); }
        catch (COMException exception) { throw new IOException("Could not open the save dialog.", exception); }
        token.ThrowIfCancellationRequested();
        if (selected is null)
            return;

        var rows = await WriteHistoryExportAsync(request, selected.Path, token);
        if (rows == 0)
            Notice(InfoBarSeverity.Informational, T("ExportNoData"));
        else
            Notice(InfoBarSeverity.Success, ViewModel.Format("ExportComplete", rows));
    }, pageToken);

    private async Task<long> WriteHistoryExportAsync(HistoryExportRequest request, string destination, CancellationToken token)
    {
        var temporary = Path.Combine(Path.GetDirectoryName(destination)!, $".battery-history-{Guid.NewGuid():N}.tmp");
        try
        {
            long rows;
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, useAsync: true))
            await using (var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)))
                rows = await ViewModel.CopyHistoryExportAsync(request, writer, token);

            token.ThrowIfCancellationRequested();
            if (rows > 0)
                File.Move(temporary, destination, overwrite: true);
            return rows;
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
