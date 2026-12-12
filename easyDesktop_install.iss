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
  Exec('taskkill.exe', '/IM easyDesktop.exe /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(750);
  // Force-kill as last resort (harmless if already stopped).
  Exec('taskkill.exe', '/IM easyDesktop.exe /F /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := True;
end;