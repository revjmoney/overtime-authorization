$exe = Join-Path $env:TEMP "overtime_tests_$PID.exe"
& "$PSScriptRoot\Build.ps1" -Test -OutExe $exe
& $exe @args
$code = $LASTEXITCODE
Remove-Item $exe
exit $code
