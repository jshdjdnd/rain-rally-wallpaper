#requires -Version 5.1
[CmdletBinding()]
param(
    [string]$Video = (Join-Path $PSScriptRoot 'local\forest-sound.mp4'),
    [string]$OutDir = (Join-Path $PSScriptRoot 'dist')
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$version = '1.0.3537.50'
$hash = '5EA526BBD728ADDA0DA4D31219267E96460494A427E4894C4E09D9F320F4B9AA'
$cache = Join-Path $root 'packages'
$sdk = Join-Path $cache $version
$zip = Join-Path $cache "webview2-$version.zip"
$compiler = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) {throw 'The 64-bit .NET Framework C# compiler is required.'}
if (!(Test-Path -LiteralPath $Video -PathType Leaf)) {throw 'Pass -Video with the path to a landscape H.264 MP4, optionally with game audio. See README.md.'}
foreach ($dir in @($cache,$sdk,$OutDir)) {New-Item -ItemType Directory -Path $dir -Force | Out-Null}
if (!(Test-Path -LiteralPath $zip)) {
    $uri = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg"
    Invoke-WebRequest -Uri $uri -OutFile $zip -UseBasicParsing -TimeoutSec 160
}
if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $hash) {throw 'WebView2 package integrity check failed.'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$items = [ordered]@{
    'Microsoft.Web.WebView2.Core.dll'='lib/net462/Microsoft.Web.WebView2.Core.dll'
    'WebView2Loader.dll'='runtimes/win-x64/native/WebView2Loader.dll'
}
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    foreach ($name in $items.Keys) {
        $entry=$archive.GetEntry($items[$name])
        if (!$entry) {throw "Missing SDK dependency $name"}
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $sdk $name),$true)
    }
} finally {$archive.Dispose()}
$files=[ordered]@{
    'Microsoft.Web.WebView2.Core.dll' = Join-Path $sdk 'Microsoft.Web.WebView2.Core.dll'
    'WebView2Loader.dll' = Join-Path $sdk 'WebView2Loader.dll'
    'WebView2-LICENSE.txt' = Join-Path $root 'assets\WebView2-LICENSE.txt'
    'assets/offline.html' = Join-Path $root 'assets\offline.html'
    'assets/day.jpg' = Join-Path $root 'assets\poster.jpg'
    'assets/forest.mp4' = (Resolve-Path -LiteralPath $Video).Path
}
$manifest=Join-Path $cache 'package.txt'
$sha=[Security.Cryptography.SHA256]::Create()
$lines=@(foreach ($name in $files.Keys) {
    $p=$files[$name]
    if ($p.Contains(',')) {throw 'Use a working path without a comma for the C# resource compiler.'}
    $name+'|'+(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash
})
$signature = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($lines -join "|"))).Replace('-','')
$sha.Dispose()
[IO.File]::WriteAllLines($manifest,(@($signature)+$lines),[Text.UTF8Encoding]::new($false))
$exe = Join-Path $OutDir 'RainRally.exe'
$opts=@('/nologo','/target:winexe','/platform:x64','/codepage:65001','/optimize+','/main:Bundle',
    "/out:$exe",('/win32icon:'+(Join-Path $root 'assets\forest.ico')),
    ('/r:'+$files['Microsoft.Web.WebView2.Core.dll']),'/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll','/r:System.Core.dll',"/resource:$manifest,package.txt")
foreach ($name in $files.Keys) {$opts+="/resource:$($files[$name]),data/$name"}
foreach ($file in @('Bundle.cs','Commands.cs','DesktopSwitch.cs','Display.cs','Rain.cs')) {
    $opts+=Join-Path $root "src\$file"
}
& $compiler @opts
if ($LASTEXITCODE -ne 0) {throw 'Compilation failed.'}
Get-Item -LiteralPath $exe | Select-Object FullName,Length
(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
