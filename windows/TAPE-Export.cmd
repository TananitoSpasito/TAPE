@echo off
setlocal
cd /d "%~dp0"
echo Creating a new private TAPE archive for Android...
node "transfer.cjs" "%LOCALAPPDATA%\TapePlayer" "." "TAPE-Library-%RANDOM%-%RANDOM%.zip"
if errorlevel 1 (echo Export failed. Check that Node.js and TAPE for Windows are installed.) else (echo Copy the new ZIP to your phone. Importing replaces the phone library.)
if /I not "%~1"=="--quiet" pause

