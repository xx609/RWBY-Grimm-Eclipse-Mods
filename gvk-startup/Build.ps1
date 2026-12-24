#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$GamePath = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RWBY_GE'),
    [switch]$Test,
    [switch]$Install
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\shared\Build-Common.ps1') -ProjectRoot $PSScriptRoot -GamePath $GamePath
$output = New-Item -ItemType Directory -Force -Path (Join-Path $dist 'Plugins')
$dll = Join-Path $output.FullName 'GvkStartupPlugin.dll'
& dotnet $csc @flags @references /target:library "/out:$dll" @sources
if ($LASTEXITCODE -ne 0) { throw 'GVK Startup compilation failed.' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'GvkStartupPlugin_description.txt') -Destination $output.FullName -Force

if ($Test) {
    & (Join-Path $PSScriptRoot 'tests\Run.ps1') -Managed $managed -Build $build -Compiler $csc -Plugin $dll -References $references
}

# Apply the repair on the destination PC. Never distribute game assemblies.
$version = [Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString(3)
$zip = Join-Path $dist "GvkStartup-$version.zip"
$archive = [IO.Compression.ZipArchive]::new([IO.File]::Create($zip), 'Create')
try {
    foreach ($file in 'Install.ps1','Repair-GvkStartup.ps1','README.md','src/StartupCommands.cs',
             'dist/Plugins/GvkStartupPlugin.dll','dist/Plugins/GvkStartupPlugin_description.txt') {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $PSScriptRoot $file), $file) | Out-Null
    }
} finally { $archive.Dispose() }
Write-Host "Packaged $zip"
if ($Install) { & (Join-Path $PSScriptRoot 'Install.ps1') -GamePath $GamePath }
