#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$GamePath = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RWBY_GE'),
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
$data = Join-Path $GamePath 'rwby-ge_Data'
$plugins = Join-Path $data 'Plugins'
$dll = 'GvkStartupPlugin.dll'
$description = 'GvkStartupPlugin_description.txt'
$commands = Join-Path $data 'StartUpCommands.txt'
if (!(Test-Path -LiteralPath $plugins -PathType Container)) { throw "Missing $plugins" }
if (Get-Process -Name 'rwby-ge' -ErrorAction SilentlyContinue) { throw 'Close RWBY first.' }

Add-Type -Path (Join-Path $PSScriptRoot 'src\StartupCommands.cs')
if ($Uninstall) {
    [StartupCommands]::Update($commands, $dll, $false)
    foreach ($name in $dll,$description) {
        $target = Join-Path $plugins $name
        if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target }
    }
    Write-Host 'Removed GVK Startup. The startup repair and other commands remain in place.'
    return
}

$source = Join-Path $PSScriptRoot 'dist\Plugins'
foreach ($name in $dll,$description) {
    if (!(Test-Path -LiteralPath (Join-Path $source $name) -PathType Leaf)) { throw "Missing $name. Run Build.ps1 first." }
}
if (!(Test-Path -LiteralPath (Join-Path $data 'Managed\gvkModAPI.dll'))) { throw 'Install GVK 1.9.0c first.' }

# Validate and repair GVK before touching any plugin or command.
& (Join-Path $PSScriptRoot 'Repair-GvkStartup.ps1') -GamePath $GamePath -Install
$updating = Test-Path -LiteralPath (Join-Path $plugins $dll)
foreach ($name in $description,$dll) {
    $from = Join-Path $source $name
    $to = Join-Path $plugins $name
    Copy-Item -LiteralPath $from -Destination $to -Force
    if ((Get-FileHash -LiteralPath $from).Hash -ne (Get-FileHash -LiteralPath $to).Hash) { throw "Copy failed for $name" }
}
if (!$updating) {
    [StartupCommands]::Update($commands, $dll, $true)
    Write-Host 'GVK Startup installed and enabled.'
} else {
    Write-Host 'GVK Startup updated. Saved choices are unchanged.'
}
