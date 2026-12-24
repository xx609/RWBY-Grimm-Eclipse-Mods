#requires -Version 7.2
using namespace System.Reflection.Metadata
using namespace System.Reflection.Metadata.Ecma335
using namespace System.Reflection.PortableExecutable

[CmdletBinding()]
param(
    [string]$GamePath = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RWBY_GE'),
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
$data = Join-Path $GamePath 'rwby-ge_Data'
$managed = Join-Path $data 'Managed'

$dist = Join-Path $PSScriptRoot 'dist'
$build = Join-Path $PSScriptRoot 'build'
$dll = Join-Path $dist 'Plugins\HoldToSprintPlugin.dll'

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
if ($sdk -notmatch '^(\S+) \[(.*)\]') { throw 'Install the .NET SDK to build Hold to Sprint.' }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$flags = @('/nologo','/noconfig','/nostdlib+','/langversion:3','/optimize+','/deterministic+','/warnaserror+')
$sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
$plugins = New-Item -ItemType Directory -Force -Path (Join-Path $dist 'Plugins')
$config = Join-Path $PSScriptRoot 'HoldToSprint.ini'
& dotnet $csc @flags @references /target:library "/out:$dll" "/resource:$config,HoldToSprint.ini" @sources
if ($LASTEXITCODE -ne 0) { throw 'Plugin compilation failed.' }
Copy-Item -LiteralPath $config, (Join-Path $PSScriptRoot 'HoldToSprintPlugin_description.txt') -Destination $plugins.FullName -Force
Write-Host "Built $dll"

$editor = Join-Path $PSScriptRoot 'SprintEditor.exe'
$compiler = Join-Path $env:SystemRoot 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'The editor requires the Windows .NET Framework 4 compiler.' }
& $compiler /nologo /target:winexe /optimize+ "/out:$editor" "/resource:$config,HoldToSprint.ini" `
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
$zip = Join-Path $dist "HoldToSprint-$version.zip"
$archive = [IO.Compression.ZipArchive]::new([IO.File]::Create($zip), 'Create')
try {
    # Keep the same relative paths as the project, including the live editor.
    foreach ($file in 'SprintEditor.exe','HoldToSprint.ini','README.md',
             'dist/Plugins/HoldToSprintPlugin.dll','dist/Plugins/HoldToSprintPlugin_description.txt') {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $PSScriptRoot $file), $file) | Out-Null
    }
} finally { $archive.Dispose() }
Write-Host "Packaged $zip"

