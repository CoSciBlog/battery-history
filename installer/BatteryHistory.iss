[Setup]
AppId=BatteryHistory
AppName=Battery History
AppVersion={#ReleaseVersion}
AppPublisher=Battery History contributors
DefaultDirName={localappdata}\Programs\Battery History
DefaultGroupName=Battery History
PrivilegesRequired=lowest
MinVersion=10.0.19045
ArchitecturesAllowed={#AllowedArchitecture}
#if Defined(Install64)
ArchitecturesInstallIn64BitMode={#AllowedArchitecture}
#endif
WizardStyle=modern
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
UninstallDisplayIcon={app}\BatteryHistory.Desktop.exe

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[CustomMessages]
english.LegacyService=An earlier Battery History installation still has its Windows service registered. Uninstall that version and run this setup again. The old uninstaller keeps the database.
english.DesktopIcon=Create a desktop shortcut
english.Startup=Start Battery History in the background when I sign in
english.Launch=Start Battery History
german.LegacyService=Der Windows-Dienst einer älteren Battery-History-Installation ist noch registriert. Deinstalliere diese Version und starte dieses Setup erneut. Die bisherige Deinstallation erhält die Datenbank.
german.DesktopIcon=Desktop-Verknüpfung erstellen
german.Startup=Battery History bei meiner Anmeldung im Hintergrund starten
german.Launch=Battery History starten

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked
Name: "userstartup"; Description: "{cm:Startup}"

[Files]
Source: "{#PayloadRoot}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Battery History"; Filename: "{app}\BatteryHistory.Desktop.exe"; Parameters: "--installed"
Name: "{userdesktop}\Battery History"; Filename: "{app}\BatteryHistory.Desktop.exe"; Parameters: "--installed"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "BatteryHistory"; ValueData: """{app}\BatteryHistory.Desktop.exe"" --installed --background"; Flags: uninsdeletevalue; Tasks: userstartup
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "BatteryHistory"; Flags: deletevalue uninsdeletevalue; Tasks: not userstartup

[Run]
Filename: "{app}\BatteryHistory.Desktop.exe"; Parameters: "--installed"; Description: "{cm:Launch}"; Flags: nowait postinstall skipifsilent

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\Battery History Collector') then
    Result := CustomMessage('LegacyService');
end;
