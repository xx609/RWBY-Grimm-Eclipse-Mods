#requires -Version 7.2

[CmdletBinding()]
param(
    [string]$GamePath = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RWBY_GE'),
    [switch]$Install,
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\shared\Build-Common.ps1') -ProjectRoot $PSScriptRoot -GamePath $GamePath
$plugins = Join-Path $data 'Plugins'
$dll = Join-Path $dist 'BetterControllerPlugin.dll'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
& (Join-Path $PSScriptRoot 'tools\New-PromptAtlas.ps1') -Assembly (Join-Path $managed 'Assembly-CSharp.dll') -Build $build
& dotnet $csc @flags @references /target:library "/out:$dll" "/resource:$build\Prompts.png,Prompts.png" "/resource:$build\Prompts.txt,Prompts.txt" @sources
if ($LASTEXITCODE -ne 0) { throw 'Plugin compilation failed.' }
$description = 'BetterControllerPlugin_description.txt'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot $description) -Destination $dist -Force
Write-Host "Built $dll"

# Build a personal, ready-to-merge folder. Only include explicitly listed files.
# In particular, the compiler reference in build\refs must never ship.
$repair = Join-Path $PSScriptRoot 'Repair-GvkStartup.ps1'
$patched = & $repair -GamePath $GamePath
$startup = Join-Path $data 'StartUpCommands.txt'
$updating = Test-Path -LiteralPath (Join-Path $plugins 'BetterControllerPlugin.dll')
$files = [ordered]@{
    'Managed/Assembly-CSharp.dll.before-better-controller' = "$patched.before-better-controller"
    'Managed/Assembly-CSharp.dll' = $patched
    'Plugins/BetterControllerPlugin.dll' = $dll
    "Plugins/$description" = Join-Path $dist $description
}
# Only a first install needs a startup command. Update ZIPs must not
# overwrite the player's toggles, even if they change after packaging.
if (!$updating) {
    $commands = Join-Path $build 'gvk-startup\StartUpCommands.txt'
    $existing = if (Test-Path -LiteralPath $startup) { [IO.File]::ReadAllLines($startup) }
    # GVK looks for a command within the first six characters of the file.
    $lines = @('/loadPlugin BetterControllerPlugin.dll') + @(
        $existing | Where-Object { $null -ne $_ -and $_ -notmatch '^\s*/?loadPlugin\s+BetterControllerPlugin(\.dll)?\s*$' }
    )
    [IO.File]::WriteAllLines($commands, [string[]]$lines)
    $files['StartUpCommands.txt'] = $commands
}
$version = [Reflection.AssemblyName]::GetAssemblyName($dll).Version.ToString(3)
$folder = Join-Path $dist "BetterController-$version-GVK-1.9.0c-local"
$zip = "$folder.zip"
$archive = [IO.Compression.ZipArchive]::new([IO.File]::Create($zip), 'Create')
try {
    foreach ($item in $files.GetEnumerator()) {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $item.Value, "rwby-ge_Data/$($item.Key)") | Out-Null
    }
} finally { $archive.Dispose() }
[IO.Compression.ZipFile]::ExtractToDirectory($zip, $folder, $true)
$package = Join-Path $folder 'rwby-ge_Data'
# A previous first-install build may have extracted this file into dist.
$packagedStartup = Join-Path $package 'StartUpCommands.txt'
if ($updating -and (Test-Path -LiteralPath $packagedStartup)) { Remove-Item -LiteralPath $packagedStartup }
function Test-PackageFiles([string]$Directory) {
    foreach ($item in $files.GetEnumerator()) {
        $path = Join-Path $Directory $item.Key
        if ((Get-FileHash -LiteralPath $item.Value).Hash -ne (Get-FileHash -LiteralPath $path).Hash) {
            throw "Copy verification failed for $path."
        }
    }
}
Test-PackageFiles $package
Write-Host "Local package for this GVK installation only: $zip"

if ($Test) {
    & (Join-Path $PSScriptRoot 'tests\Run.ps1') -Managed $managed -Build $build -Compiler $csc -Package $package -References $references
}
if ($Install) {
    if (Get-Process -Name 'rwby-ge' -ErrorAction SilentlyContinue) { throw 'Close RWBY before installing.' }
    if (!(Test-Path -LiteralPath $plugins -PathType Container)) { throw "Missing $plugins" }
    foreach ($file in 'BetterControllerPlugin.dll', $description) {
        Copy-Item -LiteralPath (Join-Path $package "Plugins\$file") -Destination $plugins -Force
    }
    & $repair -GamePath $GamePath -Install
    if (!$updating) { Copy-Item -LiteralPath $packagedStartup -Destination $startup -Force }
    Test-PackageFiles $data
    if ($updating) { Write-Host 'Better Controller updated. Your GVK plugin choices are unchanged.' }
    else { Write-Host 'Better Controller installed. Launch RWBY normally and press F7 in the main menu.' }
}
