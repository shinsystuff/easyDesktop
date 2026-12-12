[Setup]
AppName=easyDesktop
AppVersion=1.1.0
AppPublisher=easyDesktop
DefaultDirName={pf}\easyDesktop
Uninstallable=yes
Compression=lzma
SolidCompression=yes
OutputDir=Output
OutputBaseFilename=easyDesktop_Install

[Files]
Source: "publish\easyDesktop.exe"; DestDir: "{pf}\easyDesktop"; Flags: ignoreversion

[Icons]
Name: "{commonprograms}\easyDesktop"; Filename: "{pf}\easyDesktop\easyDesktop.exe"
Name: "{commondesktop}\easyDesktop"; Filename: "{pf}\easyDesktop\easyDesktop.exe"

[UninstallDelete]
Type: files; Name: "{pf}\easyDesktop\easyDesktop.exe"
