[CmdletBinding()]
param(
    [ValidateSet('App', 'Test', 'UITest', 'Terminal', 'TerminalTest')]
    [string] $Target = 'App',
    [string] $WebViewPackage
)

$ErrorActionPreference = 'Stop'
$Target = @('App','Test','UITest','Terminal','TerminalTest') | Where-Object { $_ -eq $Target }
if ($WebViewPackage) { $WebViewPackage = (Resolve-Path -LiteralPath $WebViewPackage).Path }
$out = Join-Path $PSScriptRoot "bin\$Target"
Push-Location -LiteralPath $PSScriptRoot
try {
    # Use the same compiler flags and dependency verification as both launchers.
    & '.\Build and Run.cmd' --build-only $Target $WebViewPackage
    if ($LASTEXITCODE -ne 0) { throw "Ramwell $Target build failed." }
    if ($Target -eq 'Test' -or $Target -eq 'TerminalTest') {
        $name = if ($Target -eq 'Test') { 'Check.exe' } else { 'CheckTerminal.exe' }
        & (Join-Path $out $name)
        if ($LASTEXITCODE -ne 0) { throw "$Target failed." }
    } elseif ($Target -eq 'UITest') {
        $exe = Join-Path $out 'CheckUI.exe'
        $run = New-Item -ItemType Directory -Path (Join-Path $out ([guid]::NewGuid().ToString('N')))
        $proc = Start-Process -FilePath $exe -WorkingDirectory $run.FullName -PassThru -WindowStyle Hidden
        if (!$proc.WaitForExit(120000)) { throw 'UI test timed out.' }
        $failure = Join-Path $run.FullName 'fail.txt'
        if (Test-Path -LiteralPath $failure) { throw (Get-Content -LiteralPath $failure -Raw) }
        $log = Get-Content -LiteralPath (Join-Path $run.FullName 'checks.log') -Raw
        if ($proc.ExitCode -ne 0 -or $log -notmatch 'resume and protection passed' -or
            $log -notmatch 'graceful close passed') { throw 'Incomplete UI test run.' }
        $log
    }
} finally { Pop-Location }
