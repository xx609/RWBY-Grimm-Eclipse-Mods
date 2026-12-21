param([string]$Managed, [string]$Build, [string]$Compiler, [string]$Plugin, [string[]]$References)
$ErrorActionPreference = 'Stop'
$mono = Join-Path (Split-Path $Managed) 'Mono'
$hostExe = Join-Path $Build 'MonoTestHost.exe'
$tests = Join-Path $Build 'ControllerTests.exe'
& "$env:SystemRoot\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /platform:x86 "/out:$hostExe" "$PSScriptRoot\MonoTestHost.cs"
if ($LASTEXITCODE -ne 0) { throw 'Test host compilation failed.' }
& dotnet $Compiler /nologo /noconfig /nostdlib+ /langversion:3 @References "/reference:$Plugin" "/out:$tests" "$PSScriptRoot\ControllerTests.cs"
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& $hostExe $mono $Managed (Split-Path $Plugin) $tests
if ($LASTEXITCODE -ne 0) { throw "Test host failed ($LASTEXITCODE)." }
