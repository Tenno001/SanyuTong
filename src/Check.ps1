param([string]$Destination)
$ErrorActionPreference='Stop'; $test=Join-Path (Split-Path $Destination) ('test\'+[guid]::NewGuid());New-Item $test -ItemType Directory -Force | Out-Null
Push-Location $PSScriptRoot
try{
 $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 & "$fx\csc.exe" /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ /resource:Daily.txt,Daily.txt /r:System.Net.Http.dll /r:System.Web.Extensions.dll "/out:$Destination\Tests.exe" Tests.cs Logon.cs /r:Microsoft.CSharp.dll Broker.cs Pinyin.cs Decoder.cs Storage.cs Translator.cs Daily.cs DecoderDaily.cs Rift.cs
 if($LASTEXITCODE){throw 'Test compilation failed'}
 & "$Destination\Tests.exe" $test | Tee-Object -FilePath (Join-Path $test 'tests.log')
 if($LASTEXITCODE){throw 'Tests failed'}
}finally{Pop-Location}
