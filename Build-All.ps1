#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$GamePath = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RWBY_GE'),
    [switch]$Test,
    [switch]$Install
)

$ErrorActionPreference = 'Stop'
# Controller installs the GVK startup repair used by the other two plugins.
foreach ($project in 'better-controller', 'hold-to-sprint', 'better-combat-ruby') {
    Write-Host "Building $project"
    & (Join-Path $PSScriptRoot "$project\Build.ps1") -GamePath $GamePath -Test:$Test -Install:$Install
}
