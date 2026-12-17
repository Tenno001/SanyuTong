param([int]$Bit=64,[switch]$TimeoutTest)
$ErrorActionPreference='Stop'; $root=(Resolve-Path .).Path
$test="$root\test\$([guid]::NewGuid())";New-Item -ItemType Directory -Path $test -Force | Out-Null
$p=Start-Process -FilePath "$root\stage\Sanyu.exe" -ArgumentList "--selftest `"$test`"" -PassThru -WindowStyle Hidden
try{ Start-Sleep 2;if($p.HasExited){if(Test-Path $test/error){cat $test/error};throw "Engine unavailable. Close other integrated 1.0.0 instances. Code $($p.ExitCode)"}; $extra=@();if($TimeoutTest){$extra+="ttl"}; & "$root\stage\TestHost$Bit.exe" @extra | Tee-Object -FilePath $test/host.log; if($LASTEXITCODE){throw "Host $LASTEXITCODE"}} finally {New-Item $test/stop -ItemType File|Out-Null;if(!$p.WaitForExit(8000)){throw "Self-test engine did not exit"};if($p.ExitCode){throw "Test engine code $($p.ExitCode)"};$test}

