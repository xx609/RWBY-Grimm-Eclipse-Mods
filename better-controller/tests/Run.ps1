param([string]$Managed, [string]$Build, [string]$Compiler, [string]$Package, [string[]]$References)
$ErrorActionPreference = 'Stop'
$mono = Join-Path (Split-Path $Managed) 'Mono'
$plugin = Join-Path $Package 'Plugins\BetterControllerPlugin.dll'
$runtime = (Join-Path $Package 'Managed') + ';' + $Managed
$hostExe = Join-Path $Build 'MonoTestHost.exe'
$tests = Join-Path $Build 'ControllerTests.exe'
& "$env:SystemRoot\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /platform:x86 "/out:$hostExe" "$PSScriptRoot\MonoTestHost.cs"
if ($LASTEXITCODE -ne 0) { throw 'Test host compilation failed.' }
& dotnet $Compiler /nologo /noconfig /nostdlib+ /langversion:3 @References "/reference:$Plugin" "/out:$tests" "$PSScriptRoot\ControllerTests.cs"
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
& $hostExe $mono $runtime (Split-Path $plugin) $tests
if ($LASTEXITCODE -ne 0) { throw "Test host failed ($LASTEXITCODE)." }

# Exercise GVK's actual startup parser and plugin loader in isolation. Never
# execute unrelated commands from the user's installation in the test host.
$probe = Join-Path $Build 'startup-test'
New-Item -ItemType Directory -Force -Path (Join-Path $probe 'Plugins') | Out-Null
# This host has no native Unity GUI. In a disposable test copy only, return
# before creation of GVK's startup banner and the plugin menu's GUIStyle.
$headless = [IO.File]::ReadAllBytes((Join-Path $Package 'Managed\Assembly-CSharp.dll'))
# Mono reads the invalid parameter names when creating the command delegate.
Clear-InvalidParameterNames $headless
if ($headless[0xC4680] -ne 0x72 -or $headless[0x1019CB] -ne 0x73) { throw 'Unexpected GVK UI instructions.' }
$headless[0xC4680] = 0x2A
$headless[0x1019CB] = 0x2A
[IO.File]::WriteAllBytes((Join-Path $probe 'Assembly-CSharp.dll'), $headless)
$load = '/loadPlugin BetterControllerPlugin.dll'
$startup = Join-Path $Package 'StartUpCommands.txt'
if (Test-Path -LiteralPath (Join-Path (Split-Path $Managed) 'Plugins\BetterControllerPlugin.dll')) {
    if (Test-Path -LiteralPath $startup) { throw 'Update package would overwrite saved plugin choices.' }
} else {
    $lines = [IO.File]::ReadAllLines($startup)
    if ($lines[0] -cne $load -or @($lines -match '^\s*/?loadPlugin\s+BetterControllerPlugin(\.dll)?\s*$').Count -ne 1) {
        throw 'First install requires exactly one Better Controller startup command.'
    }
}
[IO.File]::WriteAllLines((Join-Path $probe 'StartUpCommands.txt'), @($load, '/record MiXeD argument'))
$loaderTest = Join-Path $probe 'StartupProbe.exe'
& dotnet $Compiler /nologo /noconfig /nostdlib+ /langversion:3 @References "/out:$loaderTest" "$PSScriptRoot\StartupProbe.cs"
if ($LASTEXITCODE -ne 0) { throw 'Startup test compilation failed.' }
Copy-Item -LiteralPath $loaderTest -Destination (Join-Path $probe 'Plugins\BetterControllerPlugin.dll') -Force
& $hostExe $mono $probe $Managed $loaderTest
if ($LASTEXITCODE -ne 0) { throw "GVK startup test failed ($LASTEXITCODE)." }
