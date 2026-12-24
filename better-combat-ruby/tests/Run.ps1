param([string]$Managed, [string]$Build, [string]$Compiler, [string]$Plugin, [string[]]$References)
$ErrorActionPreference = 'Stop'
$mono = Join-Path (Split-Path $Managed) 'Mono'
$hostExe = Join-Path $Build 'MonoTestHost.exe'
$tests = Join-Path $Build 'RecoilTests.exe'
& "$env:SystemRoot\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /platform:x86 "/out:$hostExe" "$PSScriptRoot\MonoTestHost.cs"
if ($LASTEXITCODE -ne 0) { throw 'Test host compilation failed.' }
& dotnet $Compiler /nologo /noconfig /nostdlib+ /langversion:3 @References "/reference:$Plugin" "/out:$tests" "$PSScriptRoot\RecoilTests.cs"
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
# A disposable GVK layout with existing startup commands and no trailing newline.
$data = Join-Path $Build 'install-test\rwby-ge_Data'
$testPlugins = Join-Path $data 'Plugins'
$tempManaged = Join-Path $data 'Managed'
New-Item -ItemType Directory -Path $testPlugins,$tempManaged -Force | Out-Null
# Start with a fresh install even after a previous test run.
$testDll = Join-Path $testPlugins 'BetterCombatRubyPlugin.dll'
if (Test-Path -LiteralPath $testDll) { Remove-Item -LiteralPath $testDll }
$commands = Join-Path $data 'StartUpCommands.txt'
$before = @('/loadPlugin BetterControllerPlugin.dll', '/loadPlugin HoldToSprintPlugin.dll', '/record MiXeD argument')
[IO.File]::WriteAllText($commands, ($before -join "`r`n"))
$projectSettings = Join-Path $Build 'project-test.ini'
$settings = Join-Path $testPlugins 'BetterCombatRuby.ini'
$now = [DateTime]::UtcNow
[IO.File]::WriteAllText($projectSettings, 'RecoilMultiplier=1')
[IO.File]::SetLastWriteTimeUtc($projectSettings, $now.AddMinutes(-3))
[IO.File]::WriteAllText($settings, 'RecoilMultiplier=1.5')
[IO.File]::SetLastWriteTimeUtc($settings, $now.AddMinutes(-4))
if ((Install-RubyPlugin $data $projectSettings) -ne 1) { throw 'Incorrect reported multiplier after first edit.' }
if ([IO.File]::ReadAllText($settings) -cne 'RecoilMultiplier=1') { throw 'Project setting of 1 was ignored.' }
[IO.File]::WriteAllText($projectSettings, 'RecoilMultiplier=3')
[IO.File]::SetLastWriteTimeUtc($projectSettings, $now.AddMinutes(-2))
if ((Install-RubyPlugin $data $projectSettings) -ne 3) { throw 'Incorrect reported multiplier after second edit.' }
if ([IO.File]::ReadAllText($settings) -cne 'RecoilMultiplier=3') { throw 'Project setting of 3 was ignored.' }
& $hostExe $mono $Managed $testPlugins $tests
if ($LASTEXITCODE -ne 0) { throw "Mono tests failed ($LASTEXITCODE)." }

[IO.File]::WriteAllText($settings, 'RecoilMultiplier=2')
if ((Install-RubyPlugin $data $projectSettings) -ne 2) { throw 'Incorrect reported multiplier after game-side edit.' }
$expected = $before + '/loadPlugin BetterCombatRubyPlugin.dll'
if (([IO.File]::ReadAllLines($commands) -join '|') -cne ($expected -join '|')) { throw 'Startup command install failed.' }
if ([IO.File]::ReadAllText($settings) -cne 'RecoilMultiplier=2') { throw 'Custom settings overwritten.' }
Write-Host 'Project changes, newer game settings and command preservation passed.'

$assembly = Join-Path $tempManaged 'Assembly-CSharp.dll'
Copy-Item -LiteralPath (Join-Path $Managed 'Assembly-CSharp.dll'), (Join-Path $Managed 'gvkModAPI.dll') -Destination $tempManaged -Force
$initialHash = (Get-FileHash -LiteralPath $assembly).Hash
# The known local GVK build tries to draw a startup banner and a plugin
# menu. Skip those two native UI calls only in the headless test copy.
if ($initialHash -eq '8C8B8D9D7A784954D7E8B92EF1D3F6F621CFC92B45BEC1B7C259AD373CB5E1CD') {
    $headless = [IO.File]::ReadAllBytes($assembly)
    Clear-InvalidParameterNames $headless
    if ($headless[0xC4680] -ne 0x72 -or $headless[0x1019CB] -ne 0x73) { throw 'Unexpected GVK UI instructions.' }
    $headless[0xC4680] = 0x2A
    $headless[0x1019CB] = 0x2A
    [IO.File]::WriteAllBytes($assembly, $headless)
    $probe = Join-Path $data 'StartupProbe.exe'
    & dotnet $Compiler /nologo /noconfig /nostdlib+ /langversion:3 @References "/out:$probe" "$PSScriptRoot\StartupProbe.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Startup probe compilation failed.' }
    & $hostExe $mono $tempManaged $Managed $probe
    if ($LASTEXITCODE -ne 0) { throw "GVK startup test failed ($LASTEXITCODE)." }
} else { Write-Warning 'Skipping the startup probe for a different GVK build.' }

[IO.File]::WriteAllText($commands, ($before -join "`r`n"))
Install-RubyPlugin $data $projectSettings | Out-Null
if ([IO.File]::ReadAllText($commands) -cne ($before -join "`r`n")) { throw 'Update re-enabled a disabled plugin.' }
Write-Host 'Updating a disabled Better Combat Ruby kept it off.'
