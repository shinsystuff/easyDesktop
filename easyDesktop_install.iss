[Setup]
AppName=easyDesktop
AppVersion=0.1.1
DefaultDirName={pf}\easyDesktop
Uninstallable=yes
Compression=lzma
SolidCompression=yes
; Relative to this .iss file, so it works both locally and in CI.
OutputDir=Output
OutputBaseFilename=easyDesktop_Install

[Files]
Source: "publish\easyDesktop.exe"; DestDir: "{pf}\easyDesktop"; Flags: ignoreversion
