#requires -Version 7.2
using namespace System.Reflection.Metadata
using namespace System.Reflection.Metadata.Ecma335
using namespace System.Reflection.PortableExecutable

# Dot-sourced by the three plugin builds. Keep generated files per project
# so each plugin can be built and tested on its own.
param([string]$ProjectRoot, [string]$GamePath)

$data = Join-Path $GamePath 'rwby-ge_Data'
$managed = Join-Path $data 'Managed'
$dist = Join-Path $ProjectRoot 'dist'
$build = Join-Path $ProjectRoot 'build'
$startupTests = Join-Path $PSScriptRoot 'StartupCommandTests.cs'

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

function New-CompilerReference([string]$SourceFile, [string]$BuildFolder) {
    $bytes = [IO.File]::ReadAllBytes($SourceFile)
    Clear-InvalidParameterNames $bytes
    $folder = New-Item -ItemType Directory -Force -Path (Join-Path $BuildFolder 'refs')
    $reference = Join-Path $folder.FullName 'Assembly-CSharp.dll'
    [IO.File]::WriteAllBytes($reference, $bytes)
    return $reference
}

$references = foreach ($name in 'mscorlib','System','System.Core','UnityEngine','UnityEngine.UI','Assembly-CSharp','gvkModAPI') {
    $file = Join-Path $managed "$name.dll"
    if (!(Test-Path -LiteralPath $file)) { throw "Missing $file. Check -GamePath and the GVK installation." }
    if ($name -eq 'Assembly-CSharp') { $file = New-CompilerReference $file $build }
    "/reference:$file"
}
# Compile for Unity's Mono profile. Do not bring in the SDK's modern framework libraries.
$sdk = dotnet --list-sdks | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.*)\]') { throw 'Install the .NET SDK to build RWBY plugins.' }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$flags = @('/nologo','/noconfig','/nostdlib+','/langversion:3','/optimize+','/deterministic+','/warnaserror+')
# Compile the shared source into each DLL, in the same order as local sources.
$sources = @(
    Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'src') -Filter '*.cs' -File
    Get-Item -LiteralPath (Join-Path $PSScriptRoot 'StartupCommands.cs')
) | Sort-Object Name | ForEach-Object FullName

function New-MonoTestHost([string]$BuildFolder) {
    $hostExe = Join-Path $BuildFolder 'MonoTestHost.exe'
    & "$env:SystemRoot\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /platform:x86 "/out:$hostExe" "$PSScriptRoot\MonoTestHost.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Test host compilation failed.' }
    return $hostExe
}
