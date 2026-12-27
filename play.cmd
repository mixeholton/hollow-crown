@echo off
rem Play a match on this computer: double-click and choose who you are, "play.cmd vesper" to go straight in,
rem "play.cmd vesper quill" or "play.cmd --two" for two windows, "play.cmd --lobby" for private matches with codes
rem and to look at a match again, "play.cmd --learn" for the tutorial (docs/PLAYTEST.md).
setlocal
set "BASH="
for /f "delims=" %%g in ('where git 2^>nul') do if not defined BASH (
  if exist "%%~dpg..\bin\bash.exe" set "BASH=%%~dpg..\bin\bash.exe"
  if exist "%%~dpg..\..\bin\bash.exe" set "BASH=%%~dpg..\..\bin\bash.exe"
)
if not defined BASH (
  echo Git for Windows is needed: https://git-scm.com
  pause
  exit /b 1
)
"%BASH%" "%~dp0tools/play.sh" %*
if errorlevel 1 pause
