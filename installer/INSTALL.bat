@echo off
setlocal
set "VERSION=0.9.40"
if exist "%~dp0VERSION" for /f "usebackq delims=" %%V in ("%~dp0VERSION") do set "VERSION=%%V"
if exist "%~dp0..\VERSION" for /f "usebackq delims=" %%V in ("%~dp0..\VERSION") do set "VERSION=%%V"
title AvernesTreiner v%VERSION% Installer
set "PACKAGE=%~dp0"
set "TARGET=C:\Program Files (x86)\Grand Theft Auto V"
if exist "%TARGET%\GTA5.exe" goto target_ok
set "TARGET=%~dp0"
if exist "%TARGET%GTA5.exe" goto target_ok
echo AvernesTreiner v%VERSION% - GTA V Legacy installer
echo.
set /p TARGET=Enter the full GTA V Legacy folder path:
if not defined TARGET goto failed
set "TARGET=%TARGET:"=%"
for %%I in ("%TARGET%") do set "TARGET=%%~fI"
if not exist "%TARGET%\GTA5.exe" goto failed
:target_ok
if not exist "%TARGET%\GTA5.exe" goto failed
if not exist "%TARGET%\ScriptHookV.dll" goto missing_scripthookv
if not exist "%TARGET%\ScriptHookVDotNet2.dll" goto missing_shvdn
if not exist "%TARGET%\ScriptHookVDotNet.asi" if not exist "%TARGET%\ScriptHookVDotNet-Loader.asi" goto missing_shvdn
if not exist "%TARGET%\scripts\NativeUI.dll" goto missing_nativeui

rem Verify the .NET Framework 4.8 runtime required by this trainer.
powershell -NoProfile -Command "$k='HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full'; $r=(Get-ItemProperty $k -ErrorAction SilentlyContinue).Release; if ($r -lt 528040) { exit 1 }" >nul 2>&1
if errorlevel 1 goto missing_net48

rem Program Files installations require an elevated installer.
echo(%TARGET%| findstr /I /C:"\Program Files" >nul
if not errorlevel 1 (
  powershell -NoProfile -Command "$p=New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent()); if ($p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { exit 0 } else { exit 1 }" >nul 2>&1
  if errorlevel 1 goto admin_required
)

rem This build targets GTA V Legacy 1.0.2245.0; other builds are not validated.
for /f "usebackq delims=" %%V in (`powershell -NoProfile -Command "(Get-Item '%TARGET%\GTA5.exe').VersionInfo.FileVersion"`) do set "GTA_VERSION=%%V"
if defined GTA_VERSION if not "%GTA_VERSION%"=="1.0.2245.0" echo WARNING: detected GTA build %GTA_VERSION%; this trainer was tested against 1.0.2245.0.

if not exist "%PACKAGE%files\scripts\AvernesTreiner.dll" goto package_error
if not exist "%PACKAGE%files\scripts\AvernesTreiner\Languages\en-US.ini" goto package_error
if not exist "%PACKAGE%files\scripts\AvernesTreiner\Languages\ru-RU.ini" goto package_error
if not exist "%TARGET%\scripts" mkdir "%TARGET%\scripts"
if not exist "%TARGET%\scripts\AvernesBags" mkdir "%TARGET%\scripts\AvernesBags"
if not exist "%TARGET%\scripts\AvernesBags" goto failed
rem Grant the current user write access for diagnostics when GTA is installed under Program Files.
icacls "%TARGET%\scripts\AvernesBags" /grant "%USERDOMAIN%\%USERNAME%:(OI)(CI)M" /T /C >nul 2>&1
set "DATA=%TARGET%\scripts\AvernesTreiner"
set "DOCUMENTS="
for /f "usebackq delims=" %%D in (`powershell -NoProfile -Command "[Environment]::GetFolderPath('MyDocuments')"`) do set "DOCUMENTS=%%D"
if not defined DOCUMENTS set "DOCUMENTS=%USERPROFILE%\Documents"
set "USERDATA=%DOCUMENTS%\AvernesTreiner"
set "BACKUP=%DOCUMENTS%\AvernesTreiner_Backup\update_%RANDOM%_%RANDOM%"
if not exist "%USERDATA%" mkdir "%USERDATA%"
if not exist "%BACKUP%" mkdir "%BACKUP%"
if errorlevel 1 goto backup_failed

rem Back up current persistent data and old game-local data before migration.
if exist "%USERDATA%\*" xcopy "%USERDATA%\*" "%BACKUP%\persistent\" /E /I /Y >nul
if errorlevel 1 goto backup_failed
if exist "%DATA%\*" xcopy "%DATA%\*" "%BACKUP%\legacy-game-data\" /E /I /Y >nul
if errorlevel 1 goto backup_failed

rem Migrate from the previous game-local folder without overwriting newer Documents data.
for %%F in (Config.ini Config.ini.bak SavedVehicles.json SavedVehicles.json.bak WeaponInventory.json WeaponInventory.json.bak Favorites.json Favorites.json.bak addons.json) do (
  if not exist "%USERDATA%\%%F" if exist "%DATA%\%%F" copy "%DATA%\%%F" "%USERDATA%\%%F" >nul
  if errorlevel 1 goto migration_failed
)

rem Migrate the latest backup created by older 0.8.1 installers, if needed.
set "LEGACYBACKUP="
for /f "delims=" %%D in ('dir /b /ad /o-d "%DOCUMENTS%\AvernesTrainer_Backup" 2^>nul') do if not defined LEGACYBACKUP set "LEGACYBACKUP=%DOCUMENTS%\AvernesTrainer_Backup\%%D"
if not defined LEGACYBACKUP for /f "delims=" %%D in ('dir /b /ad /o-d "%DOCUMENTS%\AvernesTreiner_Backup" 2^>nul') do if not defined LEGACYBACKUP set "LEGACYBACKUP=%DOCUMENTS%\AvernesTreiner_Backup\%%D"
if defined LEGACYBACKUP (
  for %%F in (Config.ini Config.ini.bak SavedVehicles.json SavedVehicles.json.bak WeaponInventory.json WeaponInventory.json.bak Favorites.json Favorites.json.bak addons.json) do (
    if not exist "%USERDATA%\%%F" if exist "%LEGACYBACKUP%\%%F" copy "%LEGACYBACKUP%\%%F" "%USERDATA%\%%F" >nul
    if errorlevel 1 goto migration_failed
  )
)
if not exist "%USERDATA%\Config.ini" if exist "%APPDATA%\AvernesTreiner\Config.ini" copy "%APPDATA%\AvernesTreiner\Config.ini" "%USERDATA%\Config.ini" >nul
if errorlevel 1 goto migration_failed

copy /y "%PACKAGE%files\scripts\AvernesTreiner.dll" "%TARGET%\scripts\AvernesTreiner.dll" >nul
if errorlevel 1 goto failed
if not exist "%DATA%\Languages" mkdir "%DATA%\Languages"
xcopy "%PACKAGE%files\scripts\AvernesTreiner\Languages\*.ini" "%DATA%\Languages\" /I /Y >nul
if errorlevel 1 goto failed

echo.
echo Installation completed.
echo User data location: "%USERDATA%"
echo Backup saved to: "%BACKUP%"
echo Existing user files were migrated only when the Documents copy did not exist.
pause
exit /b 0
:missing_scripthookv
echo ERROR: ScriptHookV.dll was not found beside GTA5.exe.
echo Install Script Hook V before installing AvernesTreiner.
pause
exit /b 5
:missing_shvdn
echo ERROR: ScriptHookVDotNet2.dll and a ScriptHookVDotNet ASI loader are required in the GTA V root folder.
echo Install the compatible ScriptHookVDotNet v2 runtime first.
pause
exit /b 6
:missing_nativeui
echo ERROR: scripts\NativeUI.dll was not found.
echo Install the NativeUI dependency before installing AvernesTreiner.
pause
exit /b 7
:missing_net48
echo ERROR: Microsoft .NET Framework 4.8 is required.
echo Install .NET Framework 4.8 for Windows 7 SP1 x64, then retry.
pause
exit /b 8
:admin_required
echo ERROR: This GTA folder is under Program Files and requires administrator permissions.
echo Right-click INSTALL.bat and choose Run as administrator.
pause
exit /b 9
:migration_failed
echo ERROR: User data migration failed. Do not start the trainer; your previous files remain in the backup.
echo Backup: "%BACKUP%"
pause
exit /b 4
:backup_failed
echo ERROR: Backup failed. Installation was cancelled before replacing the trainer.
pause
exit /b 3
:package_error
echo ERROR: Installer package is incomplete.
pause
exit /b 2
:failed
echo ERROR: GTA5.exe was not found or installation failed.
echo Check the selected GTA V Legacy folder and try again.
pause
exit /b 1
