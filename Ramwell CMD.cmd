@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
call "Build and Run.cmd" --terminal
set "result=%errorlevel%"
popd
exit /b %result%
