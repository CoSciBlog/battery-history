[Setup]
AppId=BatteryHistory
AppName=Battery History
AppVersion={#ReleaseVersion}
AppPublisher=Battery History contributors
DefaultDirName={autopf}\Battery History
DisableDirPage=yes
DefaultGroupName=Battery History
PrivilegesRequired=admin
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
english.OperatorTitle=Collector access
english.OperatorPrompt=Enter the Windows account SID that may use this Collector. Run whoami /user from the intended account.
english.OperatorInvalid=Enter the intended user's SID, starting with S-1-.
english.PrepareFailed=The existing Collector could not be stopped safely. Check the service and its installation path.
english.ServiceFailed=Collector configuration failed. Check the installation log before retrying.
english.DesktopIcon=Create a desktop shortcut
english.Startup=Start Battery History at sign-in for all users
german.OperatorTitle=Zugriff auf den Collector
german.OperatorPrompt=Gib die SID des Windows-Kontos ein, das den Collector nutzen darf. Führe dazu whoami /user im vorgesehenen Konto aus.
german.OperatorInvalid=Gib die SID des vorgesehenen Kontos ein. Sie beginnt mit S-1-.
german.PrepareFailed=Der vorhandene Collector konnte nicht sicher angehalten werden. Prüfe den Dienst und seinen Installationspfad.
german.ServiceFailed=Der Collector konnte nicht eingerichtet werden. Prüfe vor einem erneuten Versuch das Installationsprotokoll.
german.DesktopIcon=Desktop-Verknüpfung erstellen
german.Startup=Battery History bei der Anmeldung aller Benutzer starten

[Tasks]
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; Flags: unchecked
Name: "startup"; Description: "{cm:Startup}"; Flags: unchecked

[Files]
Source: "{#PayloadRoot}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Battery History"; Filename: "{app}\BatteryHistory.Desktop.exe"; Parameters: "--installed"
Name: "{commondesktop}\Battery History"; Filename: "{app}\BatteryHistory.Desktop.exe"; Parameters: "--installed"; Tasks: desktopicon
Name: "{commonstartup}\Battery History"; Filename: "{app}\BatteryHistory.Desktop.exe"; Parameters: "--installed"; Tasks: startup

[Code]
var
  OperatorPage: TInputQueryWizardPage;

function ManageService(Arguments: String; var ExitCode: Integer): Boolean;
begin
  Result := Exec(ExpandConstant('{app}\Collector\BatteryHistory.Collector.exe'),
    '--manage-service ' + Arguments, ExpandConstant('{app}\Collector'), SW_HIDE, ewWaitUntilTerminated, ExitCode);
end;

function ValidSid(Value: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  if (Length(Value) < 12) or (Length(Value) > 184) or (Copy(Value, 1, 4) <> 'S-1-') then exit;
  for I := 5 to Length(Value) do
    if not ((Value[I] >= '0') and (Value[I] <= '9')) and (Value[I] <> '-') then exit;
  Result := True;
end;

procedure InitializeWizard;
begin
  OperatorPage := CreateInputQueryPage(wpSelectDir, CustomMessage('OperatorTitle'), '', CustomMessage('OperatorPrompt'));
  OperatorPage.Add('SID', False);
  OperatorPage.Values[0] := ExpandConstant('{param:OPERATOR_SID|}') ;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = OperatorPage.ID then begin
    Result := ValidSid(OperatorPage.Values[0]);
    if not Result then MsgBox(CustomMessage('OperatorInvalid'), mbError, MB_OK);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Result := '';
  if CompareText(ExpandConstant('{app}'), ExpandConstant('{autopf}\Battery History')) <> 0 then begin
    Result := CustomMessage('PrepareFailed');
    exit;
  end;
  if not ValidSid(OperatorPage.Values[0]) then begin
    Result := CustomMessage('OperatorInvalid');
    exit;
  end;
  if RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\Battery History Collector') then begin
    if not ManageService('stop', Code) or (Code <> 0) then
      Result := CustomMessage('PrepareFailed');
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
begin
  if CurStep = ssPostInstall then
    if not ManageService('configure ' + OperatorPage.Values[0], Code) or (Code <> 0) then
      RaiseException(CustomMessage('ServiceFailed'));
end;

function InitializeUninstall: Boolean;
var
  Code: Integer;
begin
  Result := ManageService('remove', Code) and (Code = 0);
end;
