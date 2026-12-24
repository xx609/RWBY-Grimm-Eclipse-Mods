param([string]$Managed, [string]$Build, [string]$Compiler, [string]$Package, [string[]]$References)
$ErrorActionPreference = 'Stop'
$mono = Join-Path (Split-Path $Managed) 'Mono'
$plugin = Join-Path $Package 'Plugins\BetterControllerPlugin.dll'
if ((Test-Path -LiteralPath (Join-Path $Package 'Managed')) -or (Test-Path -LiteralPath (Join-Path $Package 'StartUpCommands.txt'))) {
    throw 'Controller package would overwrite the game assembly or startup commands.'
}
$hostExe = New-MonoTestHost $Build
$tests = Join-Path $Build 'ControllerTests.exe'
& dotnet $Compiler /nologo /noconfig /nostdlib+ /langversion:3 @References "/reference:$Plugin" "/out:$tests" "$PSScriptRoot\ControllerTests.cs"
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& $hostExe $mono $Managed (Split-Path $plugin) $tests
if ($LASTEXITCODE -ne 0) { throw "Test host failed ($LASTEXITCODE)." }
