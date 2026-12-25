#requires -Version 7.2

[CmdletBinding()]
param(
    [string]$GamePath = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RWBY_GE'),
    [switch]$Test,
    [switch]$Install
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\shared\Build-Common.ps1') -ProjectRoot $PSScriptRoot -GamePath $GamePath
$dll = Join-Path $dist 'Plugins\BetterCombatRubyPlugin.dll'
$plugins = New-Item -ItemType Directory -Force -Path (Join-Path $dist 'Plugins')
& dotnet $csc @flags @references /target:library "/out:$dll" @sources
if ($LASTEXITCODE -ne 0) { throw 'Plugin compilation failed.' }
$ini = 'BetterCombatRuby.ini'
$description = 'BetterCombatRubyPlugin_description.txt'
foreach ($file in $ini,$description) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $plugins.FullName -Force
}
Write-Host "Built $dll"

if ($Install -or $Test) {
    Add-Type -Path (Join-Path $PSScriptRoot 'src\RecoilSettings.cs')
}

function Install-RubyPlugin([string]$DataFolder, [string]$SettingsFile) {
    $destination = Join-Path $DataFolder 'Plugins'
    if (!(Test-Path -LiteralPath $destination -PathType Container)) { throw "Missing $destination" }

    # Compare edit times so an install picks up changes from either location.
    $installedSettings = Join-Path $destination $ini
    $updating = Test-Path -LiteralPath (Join-Path $destination 'BetterCombatRubyPlugin.dll')
    $files = @('BetterCombatRubyPlugin.dll', $description)
    $projectEdit = Get-Item -LiteralPath $SettingsFile
    if ((Test-Path -LiteralPath $installedSettings) -and
        [IO.File]::GetLastWriteTimeUtc($installedSettings) -gt $projectEdit.LastWriteTimeUtc) {
        $settingsToUse = $installedSettings
        Write-Verbose "Keeping the newer settings in $installedSettings"
    } else {
        $settingsToUse = $SettingsFile
        $files += $ini
    }
    $multiplier = [BetterCombatRuby.RecoilSettings]::ReadMultiplier($settingsToUse)
    $null = [BetterCombatRuby.RecoilSettings]::ReadInvincibilitySeconds($settingsToUse)
    $null = [BetterCombatRuby.RecoilSettings]::ReadDashRecoveryMultiplier($settingsToUse)
    foreach ($file in $files) {
        $target = Join-Path $destination $file
        $source = if ($file -eq $ini) { $SettingsFile } else { Join-Path $plugins.FullName $file }
        Copy-Item -LiteralPath $source -Destination $target -Force
        if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $target).Hash) {
            throw "Copy verification failed for $file"
        }
    }
    # An installed DLL without a startup line was switched off in GVK.
    if ($updating) { return $multiplier }
    $startup = Join-Path $DataFolder 'StartUpCommands.txt'
    $existing = if (Test-Path -LiteralPath $startup) { [IO.File]::ReadAllText($startup) } else { '' }
    if ($existing -notmatch '(?im)^\s*/?loadPlugin\s+BetterCombatRubyPlugin(\.dll)?\s*$') {
        $prefix = if ($existing.Length -and !$existing.EndsWith("`n")) { "`r`n" } else { '' }
        [IO.File]::AppendAllText($startup, "$prefix/loadPlugin BetterCombatRubyPlugin.dll`r`n")
    }
    return $multiplier
}

if ($Test) {
    & (Join-Path $PSScriptRoot 'tests\Run.ps1') -Managed $managed -Build $build -Compiler $csc -Plugin $dll -References $references
}
if ($Install) {
    if (Get-Process -Name 'rwby-ge' -ErrorAction SilentlyContinue) { throw 'Close RWBY before installing.' }
    $activeMultiplier = Install-RubyPlugin $data (Join-Path $PSScriptRoot $ini)
    $installedIni = Join-Path $data "Plugins\$ini"
    $activeRecovery = [BetterCombatRuby.RecoilSettings]::ReadDashRecoveryMultiplier($installedIni)
    $activeProtection = [BetterCombatRuby.RecoilSettings]::ReadInvincibilitySeconds($installedIni)
    Write-Host "Installed Better Combat Ruby in $data\Plugins"
    Write-Host "RecoilMultiplier=$activeMultiplier, RecoilInvincibilitySeconds=$activeProtection, DashRecoveryMultiplier=$activeRecovery ($installedIni)"
    if ((Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $ini)).Hash -ne
        (Get-FileHash -LiteralPath (Join-Path $data "Plugins\$ini")).Hash) {
        Write-Host "Kept the newer game settings. Save the project INI again to apply it on the next install."
    }
}
