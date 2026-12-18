#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Toolchain,
    [Parameter(Mandatory)][string]$Runtime,
    [string]$Python='python',
    [string]$OutDir=(Join-Path $PSScriptRoot 'out'),
    [switch]$Tests
)
$ErrorActionPreference='Stop'
$Toolchain=(Resolve-Path -LiteralPath $Toolchain).Path
$Runtime=(Resolve-Path -LiteralPath $Runtime).Path
$build=Join-Path $OutDir ('build-'+[guid]::NewGuid().ToString('N').Substring(0,10))
$build=(New-Item $build -ItemType Directory -Force).FullName
$stage=(New-Item "$build\stage" -ItemType Directory).FullName
$release=(New-Item "$build\Release" -ItemType Directory).FullName
$src=Join-Path $PSScriptRoot 'src'
$stub="$build\Bootstrap.exe"
$manifest="$build\Files.txt"
$file='SanyuTong-1.1.0-win-x64.exe'
$setup=Join-Path $release $file
function Invoke-Pack {
    & $Python -B "$src\pack.py" @args
    if($LASTEXITCODE){throw 'Offline packaging failed'}
}
Invoke-Pack prepare $stage $Runtime
& "$src\Engine.ps1" -Destination $stage
& "$src\Native.ps1" -Destination $stage -Toolchain $Toolchain -Tests:$Tests
if($Tests){
    & "$src\Check.ps1" -Destination $stage
    Push-Location $build
    try {
        & "$src\Trial.ps1" 64
        & "$src\Trial.ps1" 32
    } finally {Pop-Location}
}
Invoke-Pack manifest $stage $manifest
Push-Location $src
try {
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:Trio.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:Microsoft.CSharp.dll "/resource:$manifest,Files.txt" "/out:$stub" Setup.cs Logon.cs
    if($LASTEXITCODE){throw 'Installer compilation failed'}
} finally {Pop-Location}
Invoke-Pack pack $stage $stub $setup
$proc=Start-Process -FilePath $setup -ArgumentList '--verify' -PassThru -Wait -WindowStyle Hidden
if($proc.ExitCode -ne 0){throw "Installer verification failed ($($proc.ExitCode))"}
$portable=Join-Path $release ($file.Replace('-win-x64.exe','-portable-win-x64.zip'))
Invoke-Pack portable $stage $portable
@($setup,$portable) | ForEach-Object {
    (Get-FileHash -LiteralPath $_).Hash.ToLowerInvariant()+'  '+(Split-Path -Leaf $_)
} | Set-Content -LiteralPath "$release\SHA256SUMS.txt" -Encoding ascii
Write-Output "Verified package: $release"
