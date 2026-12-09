using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using BatteryHistory.Contracts;
using Microsoft.Win32.SafeHandles;

namespace BatteryHistory.Windows;

public sealed class CollectorPipeClient(string instance = "development")
{
    public async Task<CollectorReply> RequestAsync(CollectorRequest request, CancellationToken cancellationToken = default)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var user = identity.User ?? throw new InvalidOperationException("Windows user SID unavailable.");
        var name = CollectorPipe.Name(user, instance);
        var attempts = request.Operation is CollectorOperation.EndSession or CollectorOperation.SetRecording
            or CollectorOperation.SaveAnnotation or CollectorOperation.SubmitInteractive or CollectorOperation.SaveTelemetryPreferences
            or CollectorOperation.BeginReportImport or CollectorOperation.AppendReportImport
            or CollectorOperation.CommitReportImport or CollectorOperation.CreateBackup or CollectorOperation.RestoreBackup ? 1 : 2;
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            try
            {
                await using var pipe = await ConnectAsync(name, timeout.Token).ConfigureAwait(false);
                var actualOwner = pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier));
                if (!user.Equals(actualOwner))
                    return CollectorProtocol.Failure("untrusted-server");

                await CollectorProtocol.WriteAsync(pipe, request, timeout.Token).ConfigureAwait(false);
                var reply = await CollectorProtocol.ReadAsync<CollectorReply>(pipe, timeout.Token).ConfigureAwait(false);
                return reply.Version == CollectorProtocol.Version ? reply : CollectorProtocol.Failure("version");
            }
            catch (Exception exception) when (exception is IOException or JsonException ||
                exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                // A fresh connection handles a restarted collector and stale pipe instances.
            }
            catch (UnauthorizedAccessException)
            {
                return CollectorProtocol.Failure("access-denied");
            }
        }

        return CollectorProtocol.Failure("unavailable");
    }

    public async Task<(long Rows, string? Error)> CopyHistoryExportAsync(HistoryExportRequest request, TextWriter destination,
        CancellationToken token)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var user = identity.User ?? throw new InvalidOperationException("Windows user SID unavailable.");
        using var handshake = CancellationTokenSource.CreateLinkedTokenSource(token);
        handshake.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            await using var pipe = await ConnectAsync(CollectorPipe.ExportName(user, instance), handshake.Token).ConfigureAwait(false);
            if (!user.Equals(pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier))))
                return (0, "untrusted-server");
            await CollectorProtocol.WriteAsync(pipe, request, handshake.Token).ConfigureAwait(false);

            long rows = 0;
            while (true)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(30));
                var reply = await CollectorProtocol.ReadAsync<CollectorReply>(pipe, timeout.Token).ConfigureAwait(false);
                if (reply.Version != CollectorProtocol.Version)
                    return (0, "version");
                if (reply.Error is { } error)
                    return (0, error);
                if (reply.ReadData<HistoryExportChunk>() is not { Rows: >= 0 and <= 128, Csv: not null } chunk ||
                    !chunk.Complete && chunk.Rows == 0)
                    return (0, "invalid-response");

                await destination.WriteAsync(chunk.Csv.AsMemory(), token).ConfigureAwait(false);
                rows += chunk.Rows;
                if (chunk.Complete)
                    return (rows, null);
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return (0, "unavailable");
        }
        catch (Exception exception) when (exception is JsonException or InvalidDataException)
        {
            return (0, "invalid-response");
        }
    }

    private static async Task<NamedPipeClientStream> ConnectAsync(string name, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            const uint minimalAccess = 0x00120003; // SYNCHRONIZE | READ_CONTROL | FILE_READ_DATA | FILE_WRITE_DATA
            const uint overlappedIdentification = 0x40110000; // OVERLAPPED | SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION
            var handle = CreateFile(@"\\.\pipe\" + name, minimalAccess, 0, 0, 3, overlappedIdentification, 0);
            if (!handle.IsInvalid)
                return new(PipeDirection.InOut, isAsync: true, isConnected: true, handle);

            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            if (error == 5)
                throw new UnauthorizedAccessException("The collector pipe is not accessible.");
            if (error is not 2 and not 231)
                throw new IOException("The collector pipe could not be opened.");
            await Task.Delay(TimeSpan.FromMilliseconds(100), token).ConfigureAwait(false);
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafePipeHandle CreateFile(string path, uint access, uint share, nint security, uint creation,
        uint flags, nint template);
}
