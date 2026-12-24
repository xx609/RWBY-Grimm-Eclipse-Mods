param([string]$Managed, [string]$Build, [string]$Compiler, [string]$Plugin, [string[]]$References)
$ErrorActionPreference = 'Stop'
$mono = Join-Path (Split-Path $Managed) 'Mono'
$hostExe = New-MonoTestHost $Build
$tests = Join-Path $Build 'SprintTests.exe'
& dotnet $Compiler /nologo /noconfig /nostdlib+ /langversion:3 @References "/reference:$Plugin" "/out:$tests" "$PSScriptRoot\SprintTests.cs"
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& $hostExe $mono $Managed (Split-Path $Plugin) $tests
if ($LASTEXITCODE -ne 0) { throw "Mono tests failed ($LASTEXITCODE)." }

# Exercise the installer only in a disposable folder. No other installed
# commands or plugin code are executed.
$mock = Join-Path $Build 'install-test'
$data = Join-Path $mock 'rwby-ge_Data'
$plugins = Join-Path $data 'Plugins'
$tempManaged = Join-Path $data 'Managed'
New-Item -ItemType Directory -Path $plugins,$tempManaged -Force | Out-Null
$assembly = Join-Path $tempManaged 'Assembly-CSharp.dll'
Copy-Item -LiteralPath (Join-Path $Managed 'Assembly-CSharp.dll'), (Join-Path $Managed 'gvkModAPI.dll') -Destination $tempManaged -Force
$initialHash = (Get-FileHash -LiteralPath $assembly).Hash
$commands = Join-Path $data 'StartUpCommands.txt'
$before = @('/loadPlugin BetterControllerPlugin.dll', '/record MiXeD argument')
[IO.File]::WriteAllLines($commands, [string[]]$before)
$project = Split-Path $PSScriptRoot
Add-Type -Path (Join-Path $project 'editor\Installer.cs')
[BetterSprint.Installer]::Apply($project, $mock, $true) | Out-Null
[BetterSprint.Installer]::Apply($project, $mock, $false)
[BetterSprint.Installer]::Apply($project, $mock, $false)
# With original GVK the editor leaves activation to the Plugins menu.
$expected = $before
if ($initialHash -ne '39C0AF373499E12356C32CCE649E20EB538CFC5010905DAF05BC22655D2FBD53') {
    $expected = $before + '/loadPlugin BetterSprintPlugin.dll'
}
if (([IO.File]::ReadAllLines($commands) -join '|') -cne ($expected -join '|')) { throw 'Startup command install failed.' }
if ([IO.File]::ReadAllText((Join-Path $plugins 'BetterSprint.project')) -cne (Join-Path $project 'BetterSprint.ini')) {
    throw 'The project settings file was not linked.'
}
if ($initialHash -ne (Get-FileHash -LiteralPath $assembly).Hash) { throw 'Unexpected change to game assembly.' }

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

[IO.File]::WriteAllLines($commands, [string[]]$before)
[BetterSprint.Installer]::Apply($project, $mock, $false)
if (([IO.File]::ReadAllLines($commands) -join '|') -cne ($before -join '|')) {
    throw 'Update re-enabled a disabled plugin.'
}
[IO.File]::WriteAllLines($commands, [string[]]$expected)
[BetterSprint.Installer]::Apply($project, $mock, $true)
if (([IO.File]::ReadAllLines($commands) -join '|') -cne ($before -join '|') -or (Test-Path (Join-Path $plugins 'BetterSprintPlugin.dll'))) {
    throw 'Uninstall did not restore the previous setup.'
}
Write-Host 'Project link, repeat installation, command preservation and uninstall passed.'

# Upgrade a disabled installation and an enabled one with overlapping entries.
$legacy = 'HoldToSprintPlugin.dll','HoldToSprintPlugin_description.txt','HoldToSprint.project'
foreach ($enabled in $false, $true) {
    foreach ($file in $legacy) { [IO.File]::WriteAllText((Join-Path $plugins $file), 'old') }
    $old = $before
    $renamed = $before
    if ($enabled) {
        $old = @($before[0], '/loadPlugin HoldToSprintPlugin.dll', $before[1], '/loadPlugin BetterSprintPlugin.dll')
        $renamed = @($before[0], '/loadPlugin BetterSprintPlugin.dll', $before[1])
    }
    [IO.File]::WriteAllLines($commands, [string[]]$old)
    [BetterSprint.Installer]::Apply($project, $mock, $false) | Out-Null
    if (([IO.File]::ReadAllLines($commands) -join '|') -cne ($renamed -join '|')) {
        throw 'The rename changed the plugin order or activation state.'
    }
    foreach ($file in $legacy) {
        if (Test-Path -LiteralPath (Join-Path $plugins $file)) { throw "Left obsolete file $file" }
    }
    [BetterSprint.Installer]::Apply($project, $mock, $true) | Out-Null
}
Write-Host 'Better Sprint migration, load order and disabled state passed.'
