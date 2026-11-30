@echo off
setlocal
set "VERSION=0.9.29"
if exist "%~dp0VERSION" for /f "usebackq delims=" %%V in ("%~dp0VERSION") do set "VERSION=%%V"
if exist "%~dp0..\VERSION" for /f "usebackq delims=" %%V in ("%~dp0..\VERSION") do set "VERSION=%%V"
title AvernesTreiner v%VERSION% Uninstaller
set "TARGET=%~dp0"
if exist "%TARGET%GTA5.exe" goto target_ok
echo AvernesTreiner v%VERSION% - Uninstaller
set /p TARGET=Enter the full GTA V Legacy folder path:
if not defined TARGET goto failed
set "TARGET=%TARGET:"=%"
for %%I in ("%TARGET%") do set "TARGET=%%~fI"
if not exist "%TARGET%\GTA5.exe" goto failed
:target_ok
echo(%TARGET%| findstr /I /C:"\Program Files" >nul
if not errorlevel 1 (
  powershell -NoProfile -Command "$p=New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent()); if ($p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { exit 0 } else { exit 1 }" >nul 2>&1
  if errorlevel 1 goto admin_required
)
echo This removes only AvernesTreiner.dll and its shipped language files.
echo User settings, saved vehicles, weapon inventory and diagnostics will be kept.
set /p CONFIRM=Continue? (Y/N):
if /I not "%CONFIRM%"=="Y" exit /b 0
set "DATA=%TARGET%\scripts\AvernesTreiner"
set "DOCUMENTS="
for /f "usebackq delims=" %%D in (`powershell -NoProfile -Command "[Environment]::GetFolderPath('MyDocuments')"`) do set "DOCUMENTS=%%D"
if not defined DOCUMENTS set "DOCUMENTS=%USERPROFILE%\Documents"
set "USERDATA=%DOCUMENTS%\AvernesTreiner"
set "BACKUP=%DOCUMENTS%\AvernesTreiner_Backup\uninstall_%RANDOM%_%RANDOM%"
if not exist "%BACKUP%" mkdir "%BACKUP%"
if errorlevel 1 goto backup_failed

rem Back up the full Documents data directory, including Config.ini, SavedVehicles.json,
rem WeaponInventory.json, backups and any future persistent trainer files.
if exist "%USERDATA%\*" (
  if not exist "%BACKUP%\DocumentsData" mkdir "%BACKUP%\DocumentsData"
  xcopy "%USERDATA%\*" "%BACKUP%\DocumentsData\AvernesTreiner\" /E /I /H /Y >nul
  if errorlevel 1 goto backup_failed
)

rem Preserve legacy game-local data from older releases as a separate backup.
if exist "%DATA%\*" (
  if not exist "%BACKUP%\LegacyGameData" mkdir "%BACKUP%\LegacyGameData"
  xcopy "%DATA%\*" "%BACKUP%\LegacyGameData\AvernesTreiner\" /E /I /H /Y >nul
  if errorlevel 1 goto backup_failed
)
if exist "%TARGET%\scripts\AvernesTreiner.dll" del /q "%TARGET%\scripts\AvernesTreiner.dll"
if exist "%DATA%\Languages\en-US.ini" del /q "%DATA%\Languages\en-US.ini"
if exist "%DATA%\Languages\ru-RU.ini" del /q "%DATA%\Languages\ru-RU.ini"
echo AvernesTreiner files removed. User data and other mods were left untouched.
echo Full user-data backup saved to: "%BACKUP%"
if exist "%BACKUP%" echo Backup saved to: "%BACKUP%"
pause
exit /b 0
:admin_required
echo ERROR: This GTA folder is under Program Files and requires administrator permissions.
echo Right-click UNINSTALL.bat and choose Run as administrator.
pause
exit /b 9
:backup_failed
echo ERROR: Backup failed. No trainer files were removed.
pause
exit /b 3
:failed
echo ERROR: GTA5.exe was not found. Nothing was removed.
pause
exit /b 1
