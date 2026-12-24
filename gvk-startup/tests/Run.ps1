param([string]$Managed, [string]$Build, [string]$Compiler, [string]$Plugin, [string[]]$References)
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot
$repair = Join-Path $project 'Repair-GvkStartup.ps1'
$installer = Join-Path $project 'Install.ps1'
$mono = Join-Path (Split-Path $Managed) 'Mono'
$hostExe = New-MonoTestHost $Build
$originalHash = '39C0AF373499E12356C32CCE649E20EB538CFC5010905DAF05BC22655D2FBD53'
$patchedHash = '8C8B8D9D7A784954D7E8B92EF1D3F6F621CFC92B45BEC1B7C259AD373CB5E1CD'
$gameAssembly = Join-Path $Managed 'Assembly-CSharp.dll'
$original = @($gameAssembly, "$gameAssembly.before-gvk-startup", "$gameAssembly.before-better-controller") |
    Where-Object { (Test-Path -LiteralPath $_) -and (Get-FileHash -LiteralPath $_).Hash -eq $originalHash } |
    Select-Object -First 1
if (!$original) { throw 'Tests require the supported original GVK 1.9.0c assembly or its verified backup.' }

# Use fresh plugin and command directories. Never run an installed plugin.
$mock = Join-Path $Build 'install-test'
$data = Join-Path $mock 'rwby-ge_Data'
$plugins = Join-Path $data 'Plugins'
$tempManaged = Join-Path $data 'Managed'
$assembly = Join-Path $tempManaged 'Assembly-CSharp.dll'
$commands = Join-Path $data 'StartUpCommands.txt'
$dll = Join-Path $plugins 'GvkStartupPlugin.dll'
$example = Join-Path $plugins 'Example.TestPlugin.dll'
New-Item -ItemType Directory -Path $plugins,$tempManaged -Force | Out-Null
foreach ($file in $example,$dll) { if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file } }
Copy-Item -LiteralPath (Join-Path $Managed 'gvkModAPI.dll') -Destination $tempManaged -Force
$other = '/record MiXeD argument'
[IO.File]::WriteAllText($commands, $other)
[IO.File]::WriteAllText($assembly, 'unsupported')
try { & $installer -GamePath $mock; throw 'Unknown assembly accepted.' }
catch { if ($_.Exception.Message -notlike '*Unrecognized Assembly-CSharp.dll*') { throw } }
if ((Test-Path -LiteralPath $dll) -or [IO.File]::ReadAllText($commands) -cne $other -or
    [IO.File]::ReadAllText($assembly) -cne 'unsupported') { throw 'Changed an unsupported installation.' }

Copy-Item -LiteralPath $original -Destination $assembly -Force
& $repair -GamePath $mock -Install
if ((Get-FileHash -LiteralPath $assembly).Hash -ne $patchedHash -or
    (Get-FileHash -LiteralPath "$assembly.before-gvk-startup").Hash -ne $originalHash) { throw 'Repair or backup failed.' }
& $repair -GamePath $mock -Restore
if ((Get-FileHash -LiteralPath $assembly).Hash -ne $originalHash) { throw 'Restore failed.' }
& $installer -GamePath $mock
& $installer -GamePath $mock
$expected = @('/loadPlugin GvkStartupPlugin.dll', $other)
if ((Get-FileHash -LiteralPath $dll).Hash -ne (Get-FileHash -LiteralPath $Plugin).Hash -or
    ([IO.File]::ReadAllLines($commands) -join '|') -cne ($expected -join '|')) { throw 'Standalone install failed.' }

# Skip the Unity startup banner and GUIStyle in a test-only copy of GVK.
# Supply one selected DLL to the real menu click handler, skipping the
# surrounding drawing and closing sound. Keep the actual toggle and calls.
$headless = [IO.File]::ReadAllBytes($assembly)
Clear-InvalidParameterNames $headless
$click = 0x137050
if ($headless[0xC4680] -ne 0x72 -or $headless[0x1019CB] -ne 0x73 -or
    $headless[$click+0x127] -ne 7 -or $headless[$click+0x211] -ne 0x7e) { throw 'Unexpected GVK menu instructions.' }
$headless[0xC4680] = 0x2A
$headless[0x1019CB] = 0x2A
[Array]::Clear($headless, $click, 0xC5)
[Array]::Clear($headless, $click+0xD2, 0x55)
[Array]::Clear($headless, $click+0x211, 0xBE)
$headless[$click+0x211] = 0x2A
[IO.File]::WriteAllBytes((Join-Path $data 'Assembly-CSharp.dll'), $headless)

$compile = @('/nologo','/noconfig','/nostdlib+','/langversion:3') + $References
$entry = Join-Path $data 'StartupProbe.exe'
& dotnet $Compiler @compile /target:library /nowarn:0436 "/out:$dll" @sources "$PSScriptRoot\Headless.cs"
if ($LASTEXITCODE) { throw 'Headless GVK Startup compilation failed.' }
& dotnet $Compiler @compile "/reference:$dll" "/out:$entry" "$PSScriptRoot\StartupProbe.cs" "$PSScriptRoot\StartupCommandTests.cs"
if ($LASTEXITCODE) { throw 'Startup probe compilation failed.' }
foreach ($phase in 0..3) {
    if ($phase -eq 1) {
        & dotnet $Compiler @compile /target:library "/out:$example" "$PSScriptRoot\Example.cs"
        if ($LASTEXITCODE) { throw 'Example compilation failed.' }
    }
    [IO.File]::WriteAllText((Join-Path $data 'phase.txt'), [string]$phase)
    & $hostExe $mono "$data;$plugins" $Managed $entry
    if ($LASTEXITCODE) { throw "GVK startup phase $phase failed ($LASTEXITCODE)." }
}
[IO.File]::WriteAllText($commands, $other)
& $installer -GamePath $mock
if ([IO.File]::ReadAllText($commands) -cne $other) { throw 'Update reset disabled manager.' }
[IO.File]::WriteAllLines($commands, [string[]]$expected)
& $installer -GamePath $mock -Uninstall
if ((Test-Path -LiteralPath $dll) -or ([IO.File]::ReadAllText($commands)).Trim() -cne $other -or
    (Get-FileHash -LiteralPath $assembly).Hash -ne $patchedHash) { throw 'Uninstall changed unrelated files.' }
Write-Host 'Standalone repair, backup, restore, install, disabled update and uninstall passed.'
