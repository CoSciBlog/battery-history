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
english.OperatorPrompt=Setup could not select the Windows account for Collector access. Run whoami /user from the intended account and enter the SID shown.
english.OperatorInvalid=Enter the intended user's SID, starting with S-1-.
english.PrepareFailed=The existing Collector could not be stopped safely. Check the service and its installation path.
english.ServiceFailed=Collector configuration failed. Check the installation log before retrying.
english.DesktopIcon=Create a desktop shortcut
english.Startup=Start Battery History at sign-in for all users
german.OperatorTitle=Zugriff auf den Collector
german.OperatorPrompt=Setup konnte das Windows-Konto für den Collector-Zugriff nicht auswählen. Führe whoami /user im vorgesehenen Konto aus und gib die angezeigte SID ein.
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
const
  CollectorServiceKey = 'SYSTEM\CurrentControlSet\Services\Battery History Collector';
  WtsCurrentSession = $FFFFFFFF;
  WtsUserName = 5;
  WtsDomainName = 7;
  SidTypeUser = 1;

type
  TSidBuffer = array[0..67] of Byte;

var
  OperatorPage: TInputQueryWizardPage;
  OperatorSid: String;

function WTSQuerySessionInformation(Server: THandle; Session, InfoClass: DWORD;
  var Buffer: NativeUInt; var Bytes: DWORD): BOOL;
  external 'WTSQuerySessionInformationW@wtsapi32.dll stdcall setuponly';
procedure WTSFreeMemory(Buffer: NativeUInt);
  external 'WTSFreeMemory@wtsapi32.dll stdcall setuponly';
function CopyWideString(Buffer: String; Source: NativeUInt; MaxChars: Integer): NativeUInt;
  external 'lstrcpynW@kernel32.dll stdcall setuponly';
function LookupAccountName(SystemName: NativeUInt; AccountName: String; var Sid: TSidBuffer;
  var SidBytes: DWORD; Domain: String; var DomainChars, AccountType: DWORD): BOOL;
  external 'LookupAccountNameW@advapi32.dll stdcall setuponly';
function ConvertSidToStringSid(var Sid: TSidBuffer; var Text: NativeUInt): BOOL;
  external 'ConvertSidToStringSidW@advapi32.dll stdcall setuponly';
function LocalFree(Buffer: NativeUInt): NativeUInt;
  external 'LocalFree@kernel32.dll stdcall setuponly';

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

function ReadWideString(Buffer: NativeUInt; MaxChars: Integer): String;
var
  Terminator: Integer;
begin
  Result := '';
  if (Buffer = 0) or (MaxChars < 2) then exit;
  SetLength(Result, MaxChars);
  CopyWideString(Result, Buffer, MaxChars);
  Terminator := Pos(#0, Result);
  if Terminator > 0 then SetLength(Result, Terminator - 1)
  else Result := '';
end;

function SessionText(InfoClass: DWORD): String;
var
  Buffer: NativeUInt;
  Bytes: DWORD;
begin
  Result := '';
  if not WTSQuerySessionInformation(0, WtsCurrentSession, InfoClass, Buffer, Bytes) then exit;
  try
    Result := ReadWideString(Buffer, Bytes div 2);
  finally
    WTSFreeMemory(Buffer);
  end;
end;

function SessionOperatorSid: String;
var
  UserName, DomainName, ResolvedDomain: String;
  Sid: TSidBuffer;
  SidBytes, DomainChars, AccountType: DWORD;
  Text: NativeUInt;
begin
  Result := '';
  UserName := SessionText(WtsUserName);
  DomainName := SessionText(WtsDomainName);
  if (UserName = '') or (DomainName = '') then exit;
  SidBytes := SizeOf(Sid);
  DomainChars := 256;
  SetLength(ResolvedDomain, DomainChars);
  if not LookupAccountName(0, DomainName + '\' + UserName, Sid, SidBytes,
    ResolvedDomain, DomainChars, AccountType) then exit;
  if AccountType <> SidTypeUser then exit;
  if not ConvertSidToStringSid(Sid, Text) then exit;
  try
    Result := ReadWideString(Text, 185);
  finally
    LocalFree(Text);
  end;
end;

function RegisteredOperatorSid: String;
var
  ImagePath, Prefix: String;
begin
  Result := '';
  Prefix := '"' + ExpandConstant('{autopf}\Battery History\Collector\BatteryHistory.Collector.exe') + '" --Pipe:ClientSid=';
  if RegQueryStringValue(HKLM, CollectorServiceKey, 'ImagePath', ImagePath) and
    (CompareText(Copy(ImagePath, 1, Length(Prefix)), Prefix) = 0) then
    Result := Copy(ImagePath, Length(Prefix) + 1, Length(ImagePath));
end;

procedure InitializeWizard;
begin
  OperatorSid := ExpandConstant('{param:OPERATOR_SID|}');
  if OperatorSid = '' then begin
    if RegKeyExists(HKLM, CollectorServiceKey) then
      OperatorSid := RegisteredOperatorSid
    else
      OperatorSid := SessionOperatorSid;
  end;
  OperatorPage := CreateInputQueryPage(wpSelectDir, CustomMessage('OperatorTitle'), '', CustomMessage('OperatorPrompt'));
  OperatorPage.Add('SID', False);
  OperatorPage.Values[0] := OperatorSid;
end;

function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (PageID = OperatorPage.ID) and ValidSid(OperatorSid);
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
  if RegKeyExists(HKLM, CollectorServiceKey) then begin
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
