#requires -Version 7.2

[CmdletBinding()]
param(
    [string]$GamePath = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RWBY_GE'),
    [switch]$Test,
    [switch]$Install
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\shared\Build-Common.ps1') -ProjectRoot $PSScriptRoot -GamePath $GamePath
$dll = Join-Path $dist 'Plugins\BetterSprintPlugin.dll'
$plugins = New-Item -ItemType Directory -Force -Path (Join-Path $dist 'Plugins')
$config = Join-Path $PSScriptRoot 'BetterSprint.ini'
& dotnet $csc @flags @references /target:library "/out:$dll" "/resource:$config,BetterSprint.ini" @sources
if ($LASTEXITCODE -ne 0) { throw 'Plugin compilation failed.' }
Copy-Item -LiteralPath $config, (Join-Path $PSScriptRoot 'BetterSprintPlugin_description.txt') -Destination $plugins.FullName -Force
Write-Host "Built $dll"

$editor = Join-Path $PSScriptRoot 'SprintEditor.exe'
$compiler = Join-Path $env:SystemRoot 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'The editor requires the Windows .NET Framework 4 compiler.' }
& $compiler /nologo /target:winexe /optimize+ "/out:$editor" "/resource:$config,BetterSprint.ini" `
    "$PSScriptRoot\src\Settings.cs" "$PSScriptRoot\src\Sprint.cs" "$PSScriptRoot\editor\Preview.cs" "$PSScriptRoot\editor\Editor.cs" "$PSScriptRoot\editor\Installer.cs"
if ($LASTEXITCODE -ne 0) { throw 'Editor compilation failed. Close the editor before rebuilding.' }
Write-Host "Built $editor"

if ($Test) {
    Copy-Item -LiteralPath $config -Destination $build -Force
    $result = Start-Process -FilePath $editor -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
    if ($result.ExitCode -ne 0) { throw 'Editor test failed. See build\editor-test.txt for errors.' }
    Write-Host 'Editor preview, undo and saving a test copy passed.'
    & (Join-Path $PSScriptRoot 'tests\Run.ps1') -Managed $managed -Build $build -Compiler $csc -Plugin $dll -References $references
}

$version = [Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString(3)
$zip = Join-Path $dist "BetterSprint-$version.zip"
$archive = [IO.Compression.ZipArchive]::new([IO.File]::Create($zip), 'Create')
try {
    # Keep the same relative paths as the project, including the live editor.
    foreach ($file in 'SprintEditor.exe','BetterSprint.ini','README.md',
             'dist/Plugins/BetterSprintPlugin.dll','dist/Plugins/BetterSprintPlugin_description.txt') {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $PSScriptRoot $file), $file) | Out-Null
    }
} finally { $archive.Dispose() }
Write-Host "Packaged $zip"

if ($Install) {
    Add-Type -Path (Join-Path $PSScriptRoot 'editor\Installer.cs')
    [BetterSprint.Installer]::Apply($PSScriptRoot, $GamePath, $false)
}

