[CmdletBinding()]
param(
    [ValidateSet('App', 'Test', 'UITest')]
    [string] $Target = 'App',
    [string] $WebViewPackage
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) {
    throw 'Build on Windows with the 64-bit .NET Framework 4.x compiler installed.'
}
$version = '1.0.4402.50'
$expected = 'CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B'
$packageName = "microsoft.web.webview2.$version.nupkg"
$out = Join-Path $PSScriptRoot "bin\$Target"
$null = New-Item -ItemType Directory -Path $out -Force

# Check the complete NuGet archive before extracting any build inputs.
if (!$WebViewPackage) {
    $cache = Join-Path $PSScriptRoot '.packages'
    $null = New-Item -ItemType Directory -Path $cache -Force
    $WebViewPackage = Join-Path $cache $packageName
    if (!(Test-Path -LiteralPath $WebViewPackage -PathType Leaf)) {
        $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/$packageName"
        $temp = Join-Path $cache ([guid]::NewGuid().ToString('N') + '.tmp')
        try {
            Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $temp -TimeoutSec 120
            if ((Get-FileHash -LiteralPath $temp -Algorithm SHA256).Hash -ne $expected) {
                throw 'WebView2 package did not match the pinned SHA-256.'
            }
            Move-Item -LiteralPath $temp -Destination $WebViewPackage
        } finally {
            if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
        }
    }
}
$WebViewPackage = (Resolve-Path -LiteralPath $WebViewPackage).Path
if ((Get-FileHash -LiteralPath $WebViewPackage -Algorithm SHA256).Hash -ne $expected) {
    throw 'Unexpected WebView2 package. Check the version and the SHA-256 in build.ps1.'
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($WebViewPackage)
try {
    foreach ($name in @(
        'lib/net462/Microsoft.Web.WebView2.Core.dll',
        'lib/net462/Microsoft.Web.WebView2.Wpf.dll',
        'runtimes/win-x64/native/WebView2Loader.dll',
        'LICENSE.txt', 'NOTICE.txt'
    )) {
        $entry = $archive.GetEntry($name)
        if (!$entry) { throw "Missing dependency $name" }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $out $entry.Name), $true)
    }
} finally { $archive.Dispose() }

Push-Location $PSScriptRoot
try {
    $options = @('/target:winexe', '/main:Program')
    $name = 'Ramwell.exe'
    if ($Target -eq 'Test') {
        $options = @('/target:exe', '/main:Verify')
        $name = 'Check.exe'
    } elseif ($Target -eq 'UITest') {
        $options += '/define:UI_TEST'
        $name = 'CheckUI.exe'
    }
    $exe = Join-Path $out $name
    $options += @('/nologo', '/optimize+', '/platform:x64', '/win32icon:src\ram.ico', "/out:$exe",
        '/resource:src\App.xaml,ui', '/resource:src\Updates.xaml,updates',
        '/resource:src\release-public.xml,publickey',
        "/r:$out\Microsoft.Web.WebView2.Wpf.dll", "/r:$out\Microsoft.Web.WebView2.Core.dll",
        "/r:$framework\WPF\PresentationFramework.dll", "/r:$framework\WPF\PresentationCore.dll",
        "/r:$framework\WPF\WindowsBase.dll", '/r:System.Windows.Forms.dll', '/r:System.Xaml.dll',
        '/r:System.Management.dll', '/r:System.Net.Http.dll', '/r:System.Web.Extensions.dll')
    foreach ($image in Get-ChildItem -LiteralPath 'src' -Filter '*.png' -File) {
        $options += "/resource:src\$($image.Name),$($image.BaseName)"
    }
    $sources = 'AppLookup','About','Identification','ProcessDialog','Trust','Memory','Session',
        'Themes','Tutorial','Ambient','Art','Worlds','Intelligence','Modes','Graph','Close',
        'Updates','WebUpdates' | ForEach-Object { "src\$_.cs" }
    if ($Target -eq 'Test') { $sources += 'src\Verify.cs' }
    if ($Target -eq 'UITest') { $sources += 'src\InterfaceTests.cs' }
    & $compiler @options @sources
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
    Write-Host "Built $exe"

    if ($Target -eq 'Test') {
        & $exe
        if ($LASTEXITCODE -ne 0) { throw 'Memory advisor tests failed.' }
    } elseif ($Target -eq 'UITest') {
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
