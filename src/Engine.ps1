param([string]$Destination='../stage')
$ErrorActionPreference='Stop';Push-Location $PSScriptRoot
try{
 $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 & "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /win32icon:Trio.ico /resource:Preferences.xaml,Preferences.xaml /resource:Daily.txt,Daily.txt /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /r:System.Security.dll "/lib:$fx\WPF" /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll "/out:$Destination\Sanyu.exe" Agent.cs Logon.cs /r:Microsoft.CSharp.dll Broker.cs Pinyin.cs Decoder.cs Storage.cs Translator.cs Daily.cs DecoderDaily.cs Rift.cs
 if($LASTEXITCODE){throw 'Engine build failed'}
} finally {Pop-Location}
