#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$GamePath = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RWBY_GE'),
    [switch]$Test,
    [switch]$Install
)

$ErrorActionPreference = 'Stop'
# Install the loader fix before any of the optional gameplay plugins.
foreach ($project in 'gvk-startup', 'better-controller', 'hold-to-sprint', 'better-combat-ruby') {
    Write-Host "Building $project"
    & (Join-Path $PSScriptRoot "$project\Build.ps1") -GamePath $GamePath -Test:$Test -Install:$Install
}
