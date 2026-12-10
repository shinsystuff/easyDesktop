; Inno Setup Script for easyDesktop
; Generated for easyDesktop WPF application

[Setup]
; Basic setup information
AppName=easyDesktop
AppVersion=1.0
; AppPublisher=easyDesktop
; AppPublisherURL=http://easydesktop.com
; AppSupportURL=http://support.easydesktop.com
; AppUpdatesURL=http://update.easydesktop.com
; DefaultDirName={pf}\easyDesktop
; Uninstallable=no
; DisableProgramGroupPage=yes
; DisableGroupPage=yes
; OutputBaseFilename=easyDesktop_setup

; Setup settings
Compression=lzma
SolidCompression=yes
AllowAdmin=yes
InstallModes=custom

; Icons
[Icons]
Name: "{group}"; Filename: "{group}\easyDesktop.lnk"
Name: "{commondesktop}"; Filename: "{src}\easyDesktop.exe"
Name: "{group}\Uninstall easyDesktop"; Filename: "{uninstallexe}"

; Files
[Files]
Source: "{src}\easyDesktop.exe"; DestDir: "{pf}\easyDesktop"; Flags: ignoreversion
Source: "{src}\assets\easyDesktop.ico"; DestDir: "{pf}\easyDesktop"; Flags: ignoreversion

; Tasks
[Tasks]
Name: "create_shortcut"; Description: "Create desktop shortcut"; GroupDescription: "Additional icons"; Flags: skipifdoesntexist

; Uninstaller
[UninstallDelete]
Type: filesanduninstallentries
Name: "{pf}\easyDesktop\easyDesktop.exe"; 

; Custom message
[Messages]
WelcomePageDescription=Welcome to the easyDesktop setup wizard.
FinishedPageDescription=easyDesktop has been successfully installed.