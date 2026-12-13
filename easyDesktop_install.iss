[Setup]
AppId={{1A2B3C4D-5E6F-7A8B-9C0D-1E2F3A4B5C6D}}
AppName=easyDesktop
AppVersion=2.1.0
AppPublisher=easyDesktop
AppSupportURL=https://github.com/shinsystuff/easyDesktop
DefaultDirName={pf}\easyDesktop
DefaultGroupName=easyDesktop
Uninstallable=yes
UninstallDisplayName=easyDesktop
UninstallDisplayIcon={pf}\easyDesktop\easyDesktop.exe
SetupIconFile=assets\transparentlogo.ico
Compression=lzma
SolidCompression=yes
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=Output
OutputBaseFilename=easyDesktop_Install

[Files]
Source: "publish\easyDesktop.exe"; DestDir: "{pf}\easyDesktop"; Flags: ignoreversion
Source: "publish\easyDesktop.pdb"; DestDir: "{pf}\easyDesktop"; Flags: ignoreversion
Source: "publish\assets\animatedintro.mp4"; DestDir: "{pf}\easyDesktop\assets"; Flags: ignoreversion
Source: "publish\assets\animatedintro.gif"; DestDir: "{pf}\easyDesktop\assets"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\easyDesktop"; Filename: "{pf}\easyDesktop\easyDesktop.exe"; Tasks: startmenuicon
Name: "{autodesktop}\easyDesktop"; Filename: "{pf}\easyDesktop\easyDesktop.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked
Name: "startmenuicon"; Description: "Create a Start Menu shortcut (appears in Windows Search)"; GroupDescription: "Additional shortcuts:"

[Run]
Filename: "{pf}\easyDesktop\easyDesktop.exe"; Description: "Launch easyDesktop"; Flags: nowait postinstall skipifsilent unchecked

[UninstallDelete]
Type: filesandordirs; Name: "{pf}\easyDesktop"

[Code]
function InitializeSetup(): Boolean;
var
  ResultCode: Integer;
  I: Integer;
begin
  // Gracefully terminate any running instance so the exe can be replaced.
  // First try a gentle tree kill, wait, then force-kill if needed.
  Exec('taskkill.exe', '/IM easyDesktop.exe /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(1000);

  // Poll up to 5 times (5 seconds total) to see if the process is gone.
  for I := 0 to 4 do
  begin
    Exec('tasklist.exe', '/FI "IMAGENAME eq easyDesktop.exe"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    // tasklist returns 0 even when no match; we can't easily check output here,
    // so just wait a bit and try force-kill regardless — harmless if already gone.
    Sleep(1000);
  end;

  // Last resort: force kill any remaining instance.
  Exec('taskkill.exe', '/IM easyDesktop.exe /F /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(750);

  Result := True;
end;
