@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "interactive=1"
set "target=App"
set "custom="
set "cache="
if /i "%~1"=="--terminal" set "target=Terminal"
if /i "%~1"=="--build-only" (
    set "interactive=0"
    set "target=%~2"
    set "custom=%~3"
)
pushd "%~dp0" || goto :badfolder
call :build
if errorlevel 1 goto :fail
if "%interactive%"=="0" goto :success
if /i "%target%"=="Terminal" goto :console
echo Opening Ramwell Free...
start "" /d "bin\App" "%CD%\bin\App\Ramwell.exe"
if errorlevel 1 goto :fail
goto :success

:console
"bin\Terminal\Ramwell-CMD.exe"
if errorlevel 1 goto :fail
:success
popd
exit /b 0

:fail
popd
:badfolder
echo.
echo Build or launch failed. Extract the entire ZIP to a writable folder.
echo If this copy of Ramwell is already open, close it before rebuilding.
if "%interactive%"=="1" pause
exit /b 1

:build
set "framework=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "sys=%SystemRoot%\System32"
if not exist "src\Memory.cs" (
    echo The src folder is missing. Choose Extract All on the downloaded ZIP first.
    exit /b 1
)
if not exist "%framework%\csc.exe" (
    echo The .NET Framework 4.x compiler for 64-bit Windows is missing.
    exit /b 1
)
set "name="
set "extra="
if /i "%target%"=="App" (
    set "name=Ramwell.exe"
    set "entry=/target:winexe /main:Program"
)
if /i "%target%"=="Test" (
    set "name=Check.exe"
    set "entry=/target:exe /main:Verify"
    set "extra=src\Verify.cs"
)
if /i "%target%"=="UITest" (
    set "name=CheckUI.exe"
    set "entry=/target:winexe /main:Program /define:UI_TEST"
    set "extra=src\InterfaceTests.cs"
)
if /i "%target%"=="Terminal" (
    set "name=Ramwell-CMD.exe"
    set "entry=/target:exe /main:RamwellCommand /define:RAMWELL_CMD"
    set "extra=src\Terminal.cs"
)
if /i "%target%"=="TerminalTest" (
    set "name=CheckTerminal.exe"
    set "entry=/target:exe /main:TerminalTests /define:RAMWELL_CMD"
    set "extra=src\Terminal.cs src\TerminalTests.cs"
)
if not defined name exit /b 1
set "out=bin\%target%"
if not exist "%out%\" mkdir "%out%" || exit /b 1
echo Ramwell Free  ^|  %target% build
set "version=1.0.4402.50"
set "expected=CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B"
set "package=.packages\microsoft.web.webview2.%version%.nupkg"
if defined custom set "package=%custom%"
if defined custom goto :verify
if exist "%package%" goto :verify
if not exist ".packages\" mkdir ".packages" || exit /b 1
echo Downloading Microsoft WebView2 from NuGet...
set "part=%package%.%RANDOM%-%RANDOM%.tmp"
"%sys%\curl.exe" -q -fSs --max-time 120 --retry 1 --output "%part%" "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/%version%/microsoft.web.webview2.%version%.nupkg"
if errorlevel 1 (
    echo Could not download WebView2. Check your Internet connection and try again.
    exit /b 1
)
set "cache=%package%"
set "package=%part%"

:verify
echo Verifying WebView2...
"%sys%\certutil.exe" -hashfile "%package%" SHA256 > "%out%\package.sha256"
if errorlevel 1 exit /b 1
"%sys%\findstr.exe" /i /x /c:"%expected%" "%out%\package.sha256" >nul
if errorlevel 1 (
    echo WebView2 SHA-256 mismatch. No code was built or started.
    echo Check the package or remove the cached .packages folder and try again.
    exit /b 1
)
if defined cache (
    move /y "%package%" "%cache%" >nul || exit /b 1
    set "package=%cache%"
)
"%sys%\tar.exe" -xf "%package%" -C "%out%" --strip-components 2 lib/net462/Microsoft.Web.WebView2.Core.dll lib/net462/Microsoft.Web.WebView2.Wpf.dll || exit /b 1
"%sys%\tar.exe" -xf "%package%" -C "%out%" --strip-components 3 runtimes/win-x64/native/WebView2Loader.dll || exit /b 1
"%sys%\tar.exe" -xf "%package%" -C "%out%" LICENSE.txt NOTICE.txt || exit /b 1

echo Compiling %name%...
set "art=/resource:src\logo.png,logo"
for %%i in (0 1 2 3 4 5) do call :image thumb%%i
for %%i in (0 1 2 3 4) do call :image banner%%i
"%framework%\csc.exe" %entry% /nologo /optimize+ /platform:x64 /win32icon:src\ram.ico "/out:%out%\%name%" ^
    /resource:src\App.xaml,ui /resource:src\Updates.xaml,updates /resource:src\release-public.xml,publickey %art% ^
    "/r:%out%\Microsoft.Web.WebView2.Wpf.dll" "/r:%out%\Microsoft.Web.WebView2.Core.dll" ^
    "/r:%framework%\WPF\PresentationFramework.dll" "/r:%framework%\WPF\PresentationCore.dll" "/r:%framework%\WPF\WindowsBase.dll" ^
    /r:System.Windows.Forms.dll /r:System.Xaml.dll /r:System.Management.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Security.dll ^
    src\ProcessActions.cs src\ScanSettings.cs /resource:src\ScanSettings.xaml,scansettings /resource:src\Review.xaml,review src\Limits.cs /resource:src\LimitWindow.xaml,limitwindow src\OverviewStore.cs src\AppLookup.cs src\About.cs src\Identification.cs src\ProcessDialog.cs src\Trust.cs src\Memory.cs src\Session.cs ^
    src\Themes.cs src\Tutorial.cs src\Ambient.cs src\Art.cs src\Worlds.cs src\Intelligence.cs src\Modes.cs src\Graph.cs ^
    src\Close.cs src\Updates.cs src\WebUpdates.cs %extra%
if errorlevel 1 exit /b 1
echo Built %out%\%name%
exit /b 0

:image
set "art=%art% /resource:src\%1.png,%1"
exit /b 0
