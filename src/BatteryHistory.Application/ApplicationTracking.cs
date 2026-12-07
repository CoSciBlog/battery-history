using BatteryHistory.Contracts;

namespace BatteryHistory.Application;

public interface IApplicationHistory
{
    void WriteProcesses(string owner, string boot, int session, DateTimeOffset at, IReadOnlyList<ProcessObservation> processes);
    ApplicationPage ReadApplications(string owner, DateTimeOffset from, DateTimeOffset until, ApplicationFilter filter,
        int limit, CancellationToken token);
    ApplicationDetails ReadApplication(string owner, long applicationId, DateTimeOffset from, DateTimeOffset until,
        CancellationToken token);
    bool SaveClassification(string owner, ApplicationClassification classification);
    ApplicationEvent[] ReadApplicationEvents(string owner, DateTimeOffset from, DateTimeOffset until, int limit, CancellationToken token);
    void DeleteApplications(string owner, TelemetryPreferences preferences);
}

public static class ApplicationIdentity
{
    public static (string Executable, ApplicationCategory Category) Group(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var name = file.ToLowerInvariant();
        return name switch
        {
            "firefox.exe" => ("firefox.exe", ApplicationCategory.Browser),
            "chrome.exe" or "chrome_proxy.exe" => ("chrome.exe", ApplicationCategory.Browser),
            "msedge.exe" or "msedge_proxy.exe" => ("msedge.exe", ApplicationCategory.Browser),
            "brave.exe" or "brave_proxy.exe" => ("brave.exe", ApplicationCategory.Browser),
            "ollama.exe" or "ollama_llama_server.exe" => ("ollama.exe", ApplicationCategory.ArtificialIntelligence),
            "lm studio.exe" or "llmster.exe" => ("lm studio.exe", ApplicationCategory.ArtificialIntelligence),
            "photoshop.exe" or "photoshopserver.exe" => ("photoshop.exe", ApplicationCategory.ImageEditing),
            "resolve.exe" or "fuscript.exe" => ("resolve.exe", ApplicationCategory.VideoEditing),
            "steam.exe" or "steamwebhelper.exe" => ("steam.exe", ApplicationCategory.Gaming),
            "blender.exe" or "maya.exe" => (name, ApplicationCategory.ThreeD),
            "dolphin.exe" or "pcsx2-qt.exe" or "retroarch.exe" => (name, ApplicationCategory.Emulation),
            "winword.exe" or "excel.exe" or "powerpnt.exe" or "soffice.bin.exe" => (name, ApplicationCategory.Office),
            "devenv.exe" or "code.exe" or "rider64.exe" or "dotnet.exe" or "msbuild.exe" => (name, ApplicationCategory.Development),
            "teams.exe" or "ms-teams.exe" or "discord.exe" or "zoom.exe" => (name, ApplicationCategory.Communication),
            "vlc.exe" or "mpv.exe" or "spotify.exe" => (name, ApplicationCategory.Multimedia),
            "onedrive.exe" or "onedrivestandaloneupdater.exe" => ("onedrive.exe", ApplicationCategory.Synchronization),
            "dropbox.exe" or "googledrivefs.exe" => (name, ApplicationCategory.Synchronization),
            "mousocoreworker.exe" or "usoclient.exe" or "tiworker.exe" => ("windows-update.exe", ApplicationCategory.BackgroundServices),
            "searchhost.exe" or "explorer.exe" or "applicationframehost.exe" or "dwm.exe" => (name, ApplicationCategory.WindowsSystem),
            "svchost.exe" or "services.exe" => (name, ApplicationCategory.BackgroundServices),
            _ => (name, ApplicationCategory.Other)
        };
    }
}
