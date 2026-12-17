param([string]$Toolchain,[string]$Destination='../stage',[switch]$Tests)
$ErrorActionPreference='Stop';$Toolchain=(Resolve-Path $Toolchain).Path
Push-Location $PSScriptRoot
try{
 foreach($arch in 'x86_64','i686'){
    $bit=if($arch -eq 'i686'){'32'}else{'64'}
    $bin="$Toolchain\bin\$arch-w64-mingw32"
    $flags=@('-std=c++17','-Wall','-Wno-dll-attribute-on-redeclaration','-O2','-static','-s','-Wl,--nxcompat,--dynamicbase','-lole32','-loleaut32','-lgdi32','-luser32','-ladvapi32','-luuid')
    $obj="$Destination\icon$bit.o"
    & "$bin-windres.exe" icon.rc -o $obj
    if($LASTEXITCODE){throw 'Resource error'}
    & "$bin-clang++.exe" -shared '-Wl,--kill-at' Tip.cpp Com.cpp $obj -o "$Destination\Sanyu$bit.dll" @flags
    if($LASTEXITCODE){throw 'TIP build failed'}
    Remove-Item -LiteralPath $obj
    if($Tests){& "$bin-clang++.exe" TestHost.cpp -o "$Destination\TestHost$bit.exe" @flags;if($LASTEXITCODE){throw 'Test host build failed'}}
 }
}finally{Pop-Location}
