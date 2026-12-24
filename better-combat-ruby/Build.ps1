#requires -Version 7.2
using namespace System.Reflection.Metadata
using namespace System.Reflection.Metadata.Ecma335
using namespace System.Reflection.PortableExecutable

[CmdletBinding()]
param(
    [string]$GamePath = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RWBY_GE'),
    [switch]$Test,
    [switch]$Install
)

$ErrorActionPreference = 'Stop'
$data = Join-Path $GamePath 'rwby-ge_Data'
$managed = Join-Path $data 'Managed'

$dist = Join-Path $PSScriptRoot 'dist'
$build = Join-Path $PSScriptRoot 'build'
$dll = Join-Path $dist 'Plugins\BetterCombatRubyPlugin.dll'

# GVK 1.9.0c has out-of-range parameter names, which Roslyn rejects (CS0570).
# Omit only invalid names for the compiler and the reflection-based loader
# probe. Never apply this to a file that will be packaged or installed.
function Clear-InvalidParameterNames([byte[]]$Bytes) {
    $reader = [PEReader]::new([IO.MemoryStream]::new($bytes))
    try {
        $metadata = [PEReaderExtensions]::GetMetadataReader($reader)
        $table = [TableIndex]::Param
        $size = [MetadataReaderExtensions]::GetTableRowSize($metadata, $table)
        $rows = [MetadataReaderExtensions]::GetTableRowCount($metadata, $table)
        $names = [MetadataReaderExtensions]::GetHeapSize($metadata, [HeapIndex]::String)
        $offset = $reader.PEHeaders.MetadataStartOffset + [MetadataReaderExtensions]::GetTableMetadataOffset($metadata, $table)
        # Each Param row starts with two 16-bit fields, followed by its name index.
        if ($size -eq 8) {
            for ($i = 0; $i -lt $rows; $i++) {
                $index = $offset + $i * $size + 4
                if ([BitConverter]::ToUInt32($bytes, $index) -ge $names) { [Array]::Clear($bytes, $index, 4) }
            }
        }
    } finally { $reader.Dispose() }
}

function New-CompilerReference([string]$SourceFile) {
    $bytes = [IO.File]::ReadAllBytes($SourceFile)
    Clear-InvalidParameterNames $bytes
    $folder = New-Item -ItemType Directory -Force -Path (Join-Path $build 'refs')
    $reference = Join-Path $folder.FullName 'Assembly-CSharp.dll'
    [IO.File]::WriteAllBytes($reference, $bytes)
    return $reference
}

$references = foreach ($name in 'mscorlib','System','System.Core','UnityEngine','UnityEngine.UI','Assembly-CSharp','gvkModAPI') {
    $file = Join-Path $managed "$name.dll"
    if (!(Test-Path -LiteralPath $file)) { throw "Missing $file. Check -GamePath and the GVK installation." }
    if ($name -eq 'Assembly-CSharp') { $file = New-CompilerReference $file }
    "/reference:$file"
}
# Compile for Unity's Mono profile. Do not bring in the SDK's modern framework libraries.
$sdk = dotnet --list-sdks | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.*)\]') { throw 'Install the .NET SDK to build Better Combat Ruby.' }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$flags = @('/nologo','/noconfig','/nostdlib+','/langversion:3','/optimize+','/deterministic+','/warnaserror+')
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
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
    Write-Host "Installed Better Combat Ruby in $data\Plugins"
    Write-Host "RecoilMultiplier=$activeMultiplier ($data\Plugins\$ini)"
    if ((Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $ini)).Hash -ne
        (Get-FileHash -LiteralPath (Join-Path $data "Plugins\$ini")).Hash) {
        Write-Host "Kept the newer game settings. Save the project INI again to apply it on the next install."
    }
}
