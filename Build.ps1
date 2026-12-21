#requires -Version 7.0
using namespace System.Reflection.Metadata
using namespace System.Reflection.Metadata.Ecma335
using namespace System.Reflection.PortableExecutable

[CmdletBinding()]
param(
    [string]$GamePath = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RWBY_GE'),
    [switch]$Install,
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
$managed = Join-Path $GamePath 'rwby-ge_Data\Managed'
$plugins = Join-Path $GamePath 'rwby-ge_Data\Plugins'
$dist = Join-Path $PSScriptRoot 'dist'
$build = Join-Path $PSScriptRoot 'build'
$dll = Join-Path $dist 'BetterControllerPlugin.dll'

# GVK 1.9.0c has out-of-range parameter names, which Roslyn rejects (CS0570).
# Omit only invalid names in a compiler reference. The game and test runtime
# always load the original DLL. Never put the reference in the plugin folder.
function New-CompilerReference([string]$SourceFile) {
    $bytes = [IO.File]::ReadAllBytes($SourceFile)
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
if ($sdk -notmatch '^(\S+) \[(.*)\]') { throw 'Install the .NET SDK to build Better Controller.' }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$flags = @('/nologo','/noconfig','/nostdlib+','/langversion:3','/optimize+','/deterministic+','/warnaserror+')
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
New-Item -ItemType Directory -Force -Path $dist | Out-Null
& dotnet $csc @flags @references /target:library "/out:$dll" @sources
if ($LASTEXITCODE -ne 0) { throw 'Plugin compilation failed.' }
$description = 'BetterControllerPlugin_description.txt'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot $description) -Destination $dist -Force
Write-Host "Built $dll"

if ($Test) {
    New-Item -ItemType Directory -Force -Path $build | Out-Null
    & (Join-Path $PSScriptRoot 'tests\Run.ps1') -Managed $managed -Build $build -Compiler $csc -Plugin $dll -References $references
}
if ($Install) {
    if (Get-Process -Name 'rwby-ge' -ErrorAction SilentlyContinue) { throw 'Close RWBY before installing.' }
    if (!(Test-Path -LiteralPath $plugins -PathType Container)) { throw "Missing $plugins" }
    $target = Join-Path $plugins 'BetterControllerPlugin.dll'
    Copy-Item -LiteralPath $dll -Destination $target -Force
    Copy-Item -LiteralPath (Join-Path $dist $description) -Destination $plugins -Force
    if ((Get-FileHash -LiteralPath $dll).Hash -ne (Get-FileHash -LiteralPath $target).Hash) { throw 'Copy verification failed.' }
    Write-Host "Installed $target"
    Write-Host 'Enable BetterController in Mods > More... > Plugins each time you launch the game.'
}
