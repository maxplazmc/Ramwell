@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "sys=%SystemRoot%\System32"
set "ps=%sys%\WindowsPowerShell\v1.0\powershell.exe"
if not defined LOCALAPPDATA exit /b 1
if not exist "%LOCALAPPDATA%\" exit /b 1
set "base=%LOCALAPPDATA%\Programs"
set "dest=%base%\Ramwell CMD"
set "stamp=.ramwell-cli-v1"
set "owned=ramwell.exe Microsoft.Web.WebView2.Core.dll Microsoft.Web.WebView2.Wpf.dll WebView2Loader.dll LICENSE.txt NOTICE.txt Ramwell-LICENSE.txt"
if /i "%~nx0"=="ramwell-uninstall.cmd" goto :remove
if /i "%~1"=="uninstall" goto :remove
if /i "%~1"=="--upgrade" goto :upgrade
if not "%~1"=="" if /i not "%~1"=="--no-start" (
    echo Usage: install.cmd [--no-start or uninstall]
    exit /b 2
)
echo.
echo   Ramwell CMD  /  Windows x64  /  Personal install
echo   Installing to "%dest%" and adding it to your user PATH.
echo.
if not exist "%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" (
    echo This build needs the 64-bit .NET Framework compiler on Windows 11.
    exit /b 1
)
if not exist "%base%\" mkdir "%base%" || exit /b 1
if exist "%dest%" (
    call :checkOwned || exit /b 1
)
set "stage=RamwellStage-%RANDOM%-%RANDOM%-%RANDOM%"
set "work=%base%\%stage%"
mkdir "%work%" || exit /b 1
pushd "%work%" || exit /b 1
call :prepare
if errorlevel 1 goto :failed
call :publish
if errorlevel 1 goto :failed
popd
call :discardStage
echo.
echo   Installed. Open a new Command Prompt and type ramwell
echo   To remove this copy, type ramwell-uninstall
echo.
if /i "%~1"=="--no-start" exit /b 0
"%dest%\ramwell.exe"
exit /b %errorlevel%

:upgrade
rem Give the launching console time to exit before checking for running copies.
"%ps%" -NoProfile -NonInteractive -Command "Start-Sleep -Seconds 2"
call "%~f0" --no-start
if errorlevel 1 (
    echo Could not update. Close other Ramwell CMD windows and retry.
    pause
    exit /b 1
)
"%dest%\ramwell.exe"
exit /b %errorlevel%

:failed
popd
if exist "%work%\previous\" (
    echo Kept the previous installation in "%work%\previous".
) else (
    call :discardStage
)
echo Ramwell CMD installation failed. See the message above.
exit /b 1

:prepare
rem Pin the reviewed Free sources. Update these two values together for a new build.
set "rev=8493e63910c256bb140924b2309e325303808aa5"
set "digest=E26670496CE747B6056CDF967D313AD4862AF34FD6182E32EA4503FCA40912E2"
echo   1/3  Downloading Ramwell Free from GitHub...
"%sys%\curl.exe" -q -fSs --proto "=https" --retry 1 --max-time 120 --output source.zip "https://codeload.github.com/maxplazmc/Ramwell/zip/%rev%"
if errorlevel 1 exit /b 1
"%sys%\certutil.exe" -hashfile source.zip SHA256 > source.sha256 || exit /b 1
"%sys%\findstr.exe" /i /x /c:"%digest%" source.sha256 >nul
if errorlevel 1 (
    echo The source SHA-256 did not match. Nothing was built. Get the latest command from GitHub.
    exit /b 1
)
"%sys%\tar.exe" -xf source.zip --strip-components 1 || exit /b 1
echo   2/3  Building the terminal assistant...
call "Build and Run.cmd" --build-only Terminal
if errorlevel 1 exit /b 1
mkdir ready || exit /b 1
copy /y "bin\Terminal\Ramwell-CMD.exe" "ready\ramwell.exe" >nul || exit /b 1
for %%F in (Microsoft.Web.WebView2.Core.dll Microsoft.Web.WebView2.Wpf.dll WebView2Loader.dll LICENSE.txt NOTICE.txt) do (
    copy /y "bin\Terminal\%%F" ready\ >nul || exit /b 1
)
copy /y LICENSE "ready\Ramwell-LICENSE.txt" >nul || exit /b 1
copy /y "%~f0" "ready\ramwell-uninstall.cmd" >nul || exit /b 1
> "ready\%stamp%" echo %rev%
if not exist "ready\%stamp%" exit /b 1
"ready\ramwell.exe" help >nul || exit /b 1
exit /b 0

:checkOwned
if not exist "%dest%\%stamp%" (
    echo The destination exists and is not a Ramwell CMD installation. No changes made.
    exit /b 1
)
rem A replacement must never sweep unrelated files into a temporary directory.
"%ps%" -NoProfile -NonInteractive -Command ^
  "$ErrorActionPreference='Stop'; $dir=Get-Item -LiteralPath $env:dest -Force;" ^
  "$known=($env:owned.Split(' ')) + @($env:stamp,'ramwell-uninstall.cmd');" ^
  "if($dir.Attributes -band [IO.FileAttributes]::ReparsePoint){echo 'Cannot use a linked install folder.'; exit 1};" ^
  "foreach($f in $dir.GetFileSystemInfos()){if($f.Name -notin $known -or ($f.Attributes -band 1040)){echo 'Unexpected files or links in Ramwell CMD. Move them out first.'; exit 1}};" ^
  "if(Get-Process -Name ramwell -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq ($env:dest+'\ramwell.exe')}){echo 'Close Ramwell CMD and try again.'; exit 1}"
exit /b %errorlevel%

:publish
echo   3/3  Setting up the ramwell command...
if /i not "%CD%"=="%work%" exit /b 1
if not exist "ready\%stamp%" exit /b 1
if exist "%dest%" (
    call :checkOwned || exit /b 1
    move "%dest%" previous >nul || exit /b 1
)
move ready "%dest%" >nul || goto :restore
call :userPath add
if not errorlevel 1 exit /b 0
move "%dest%" ready >nul || exit /b 1
:restore
if exist previous\ move previous "%dest%" >nul
exit /b 1

:userPath
rem Keep the original registry type, unexpanded variables, order and empty entries.
set "action=%~1"
"%ps%" -NoProfile -NonInteractive -Command ^
  "$ErrorActionPreference='Stop'; $key=[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment',$true);" ^
  "$old=$key.GetValue('Path',$null,'DoNotExpandEnvironmentNames'); $dir=$env:dest;" ^
  "if($dir.Contains(';')){echo 'This installation path contains a semicolon.'; exit 1};" ^
  "$kind=if($null -eq $old){'ExpandString'}else{$key.GetValueKind('Path')};" ^
  "if([string]$kind -notin @('String','ExpandString')){echo 'Unexpected user PATH format.'; exit 1};" ^
  "$parts=@(([string]$old).Split(';')); $keep=@($parts | Where-Object {$_.Trim().TrimEnd('\') -ne $dir});" ^
  "if($env:action -eq 'add'){if($keep.Count -lt $parts.Count){exit 0}; $new=if($old){$old+';'+$dir}else{$dir}}" ^
  "else{if($keep.Count -eq $parts.Count){exit 0}; $new=$keep -join ';'};" ^
  "if($new.Length -gt 32766){throw 'The user PATH is too long.'};" ^
  "$q=[char]34; $signature='[System.Runtime.InteropServices.DllImport('+$q+'user32.dll'+$q+',CharSet=System.Runtime.InteropServices.CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h,uint m,IntPtr w,string l,uint f,uint t,out UIntPtr r);';" ^
  "Add-Type -Namespace Ramwell -Name Notify -MemberDefinition $signature;" ^
  "if($new.Length){$key.SetValue('Path',$new,$kind)}else{$key.DeleteValue('Path',$false)}; $key.Close();" ^
  "$result=[UIntPtr]::Zero; [void][Ramwell.Notify]::SendMessageTimeout([IntPtr]65535,26,[IntPtr]::Zero,'Environment',2,1000,[ref]$result)"
exit /b %errorlevel%

:discardStage
rem Only remove the unique child directory created by this run.
"%ps%" -NoProfile -NonInteractive -Command ^
  "$ErrorActionPreference='Stop'; $dir=Get-Item -LiteralPath $env:work -Force;" ^
  "if($dir.Parent.FullName -ne $env:base -or $dir.Name -ne $env:stage -or $dir.Name -notmatch '^RamwellStage-\d+-\d+-\d+$' -or ($dir.Attributes -band 1024)){throw 'Unexpected staging folder.'};" ^
  "Remove-Item -LiteralPath $dir.FullName -Recurse -Force"
if errorlevel 1 echo Could not clean the staging folder "%work%".
exit /b 0

:remove
call :checkOwned || exit /b 1
echo This removes only Ramwell CMD from "%dest%" and your user PATH.
"%sys%\choice.exe" /c YN /n /m "Continue? [Y/N] "
if errorlevel 2 exit /b 0
if not errorlevel 1 exit /b 1
if exist "%dest%\ramwell.exe" del /q "%dest%\ramwell.exe"
if exist "%dest%\ramwell.exe" (
    echo Close Ramwell CMD and try again.
    exit /b 1
)
call :userPath remove || exit /b 1
for %%F in (%owned% %stamp%) do if exist "%dest%\%%F" del /q "%dest%\%%F"
echo Removed Ramwell CMD. Reopen Command Prompt to refresh PATH.
rem Leave the batch context before removing this file. Only remove the directory if empty.
(goto) 2>nul & del /q "%dest%\ramwell-uninstall.cmd" & rd "%dest%"
