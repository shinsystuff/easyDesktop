[Setup]
AppId={{1A2B3C4D-5E6F-7A8B-9C0D-1E2F3A4B5C6D}}
AppName=easyDesktop
AppVersion=1.1.2
AppPublisher=easyDesktop
AppSupportURL=https://github.com/shinsystuff/easyDesktop
DefaultDirName={pf}\easyDesktop
DefaultGroupName=easyDesktop
Uninstallable=yes
UninstallDisplayName=easyDesktop
UninstallDisplayIcon={pf}\easyDesktop\easyDesktop.exe
Compression=lzma
SolidCompression=yes
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=Output
OutputBaseFilename=easyDesktop_Install

[Files]
Source: "publish\easyDesktop.exe"; DestDir: "{pf}\easyDesktop"; Flags: ignoreversion
Source: "publish\easyDesktop.pdb"; DestDir: "{pf}\easyDesktop"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\easyDesktop"; Filename: "{pf}\easyDesktop\easyDesktop.exe"
Name: "{autodesktop}\easyDesktop"; Filename: "{pf}\easyDesktop\easyDesktop.exe"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Run]
Filename: "{pf}\easyDesktop\easyDesktop.exe"; Description: "Launch easyDesktop"; Flags: nowait postinstall skipifsilent unchecked

[UninstallDelete]
Type: filesandordirs; Name: "{pf}\easyDesktop"

[Code]
function InitializeSetup(): Boolean;
var
  ResultCode: Integer;
begin
  // Gracefully terminate any running instance so the exe can be replaced.
  // Use /T to kill the process tree; /F is only used as a last resort
  // because force-killing can leave the .NET single-file extraction
  // folder locked/corrupted, which makes the app fail to start.
  Exec('taskkill.exe', '/IM easyDesktop.exe /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

  // Wait a moment for handles to release.
  Sleep(750);

  // If still running, force-kill.
  if IsProcessRunning('easyDesktop.exe') then
    Exec('taskkill.exe', '/IM easyDesktop.exe /F /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);

  Result := True;
end;

function IsProcessRunning(ProcName: string): Boolean;
var
  WMI: Variant;
  Query: string;
  Items: Variant;
begin
  Result := False;
  try
    WMI := CreateOleObject('WbemScripting.SWbemLocator');
    WMI := WMI.ConnectServer('.', 'root\cimv2');
    Query := 'SELECT ProcessId FROM Win32_Process WHERE Name = ''' + ProcName + '''';
    Items := WMI.ExecQuery(Query);
    if (VarIsNull(Items) = False) and (Items.Count > 0) then
      Result := True;
  except
    Result := False;
  end;
end;