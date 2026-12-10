@echo off
title easyDesktop Installer
echo.
echo easyDesktop Installer
echo ==================
echo.

:: Set variables
set "APP_DIR=%~dp0"
set "DEFAULT_INSTALL=%USERPROFILE%\AppData\Local\easyDesktop"
set "START_MENU=%APPDATA%\Microsoft\Windows\Start Menu\Programs\easyDesktop"

:: Ask for installation directory
set /p "INSTALL_PATH=Enter installation path (default: %DEFAULT_INSTALL%): "
if "%INSTALL_PATH%"=="" set "INSTALL_PATH=%DEFAULT_INSTALL%"

echo.
echo Installing easyDesktop to: %INSTALL_PATH%
echo.

:: Create installation directory
if not exist "%INSTALL_PATH%" (
    mkdir "%INSTALL_PATH%"
    if %errorlevel% neq 0 (
        echo Error creating directory: %INSTALL_PATH%
        pause
        exit /b 1
    )
)

:: Copy files
echo Copying files...
xcopy "%APP_DIR%\bin\Release\net10.0-windows\win-x86\publish\*" "%INSTALL_PATH%" /E /I /H /Y
if %errorlevel% neq 0 (
    echo Warning: Some files may not have copied successfully
)

:: Create Start Menu shortcut
if not exist "%START_MENU%" (
    mkdir "%START_MENU%"
)

echo Creating shortcut...
echo @echo off > "%START_MENU%\easyDesktop.lnk"
echo "%INSTALL_PATH%\easyDesktop.exe" >> "%START_MENU%\easyDesktop.lnk"
echo start "" "%INSTALL_PATH%\easyDesktop.exe" >> "%START_MENU%\easyDesktop.lnk"

:: Create desktop shortcut
echo Creating desktop shortcut...
set "DESKTOP=%USERPROFILE%\Desktop"
if exist "%DESKTOP%" (
    echo @echo off > "%DESKTOP%\easyDesktop.lnk"
    echo "%INSTALL_PATH%\easyDesktop.exe" >> "%DESKTOP%\easyDesktop.lnk"
)

echo.
echo Installation complete!
echo.
echo easyDesktop has been installed to: %INSTALL_PATH%
echo.
echo A shortcut has been created on your desktop and in the Start Menu.
echo.
pause