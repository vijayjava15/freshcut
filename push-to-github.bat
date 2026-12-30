@echo off
rem Saves the game to GitHub. Double-click it whenever you are happy with a change.
setlocal
cd /d "%~dp0"
set "REPO=https://github.com/vijayjava15/freshcut.git"
if not exist ".godot" mkdir ".godot"
set "LOG=.godot\push-log.txt"
echo Started %date% %time% > "%LOG%"

where git >nul 2>nul
if errorlevel 1 goto nogit
if not exist "project.godot" goto wrongfolder

if exist ".git" goto ready
echo Setting up Git for this folder...
git init -b main >> "%LOG%" 2>&1
if errorlevel 1 goto failed
git config user.name "Vijay"
git config user.email "vijayjava15@users.noreply.github.com"

:ready
git remote get-url origin >nul 2>nul
if errorlevel 1 git remote add origin %REPO%
git remote set-url origin %REPO%

set "MSG="
set /p "MSG=What changed? (just press Enter for a normal save): "
if not defined MSG set "MSG=Save the game project"
set "MSG=%MSG:"='%"

git add -A >> "%LOG%" 2>&1
if errorlevel 1 goto failed
git diff --cached --quiet
if not errorlevel 1 goto push
git commit -m "%MSG%" >> "%LOG%" 2>&1
if errorlevel 1 goto failed

:push
echo Sending to GitHub. If a sign-in window opens, use the vijayjava15 account...
git push -u origin HEAD:main >> "%LOG%" 2>&1
if not errorlevel 1 goto done

echo Checking whether GitHub already has other files...
git fetch origin main >> "%LOG%" 2>&1
if errorlevel 1 goto failed
git rebase origin/main >> "%LOG%" 2>&1
if errorlevel 1 goto conflict
git push -u origin HEAD:main >> "%LOG%" 2>&1
if errorlevel 1 goto failed

:done
echo RESULT OK >> "%LOG%"
echo.
echo DONE. Your game is on GitHub: https://github.com/vijayjava15/freshcut
goto end

:conflict
git rebase --abort >> "%LOG%" 2>&1
echo RESULT CONFLICT >> "%LOG%"
echo.
echo GitHub has files that clash with yours. Nothing was lost. Tell Claude.
goto show

:nogit
echo RESULT NOGIT >> "%LOG%"
echo.
echo Git is not installed. Run this in PowerShell, then try again:
echo     winget install --id Git.Git -e
goto end

:wrongfolder
echo RESULT WRONGFOLDER >> "%LOG%"
echo.
echo This file must stay in the first-cut project folder.
goto end

:failed
echo RESULT FAILED >> "%LOG%"
echo.
echo It did not work. Nothing was lost. This is what Git said:

:show
echo ----------------------------------------
type "%LOG%"
echo ----------------------------------------

:end
echo.
pause
