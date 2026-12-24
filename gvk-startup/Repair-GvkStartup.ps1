#requires -Version 7.2
<#
.SYNOPSIS
Repairs startup command arguments in the tested Windows build of GVK 1.9.0c.
.DESCRIPTION
By default the script stages the fixed DLL and a backup in build\gvk-startup.
With RWBY closed, -Install replaces the installed assembly and backs it up.
Install.ps1 installs the optional plugin that remembers menu choices.
-Restore returns the original GVK assembly, including from a legacy backup.
#>
[CmdletBinding(SupportsShouldProcess, DefaultParameterSetName = 'Stage')]
param(
    [string]$GamePath = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RWBY_GE'),
    [Parameter(Mandatory, ParameterSetName = 'Install')][switch]$Install,
    [Parameter(Mandatory, ParameterSetName = 'Restore')][switch]$Restore
)

$ErrorActionPreference = 'Stop'
$data = Join-Path $GamePath 'rwby-ge_Data'
$assembly = Join-Path $data 'Managed\Assembly-CSharp.dll'
$backup = "$assembly.before-gvk-startup"
$legacyBackup = "$assembly.before-better-controller"
$originalHash = '39C0AF373499E12356C32CCE649E20EB538CFC5010905DAF05BC22655D2FBD53'
$patchedHash = '8C8B8D9D7A784954D7E8B92EF1D3F6F621CFC92B45BEC1B7C259AD373CB5E1CD'
$hash = (Get-FileHash -LiteralPath $assembly).Hash
if ($hash -ne $originalHash -and $hash -ne $patchedHash) {
    throw "This repair is for the tested Windows GVK 1.9.0c build. Unrecognized Assembly-CSharp.dll ($hash)."
}
if ($hash -eq $patchedHash -and !(Test-Path -LiteralPath $backup) -and (Test-Path -LiteralPath $legacyBackup)) {
    $backup = $legacyBackup
}

if ($Install -or $Restore) {
    if (Get-Process -Name 'rwby-ge' -ErrorAction SilentlyContinue) { throw 'Close RWBY before changing the GVK assembly.' }
    if (Test-Path -LiteralPath $backup) {
        if ((Get-FileHash -LiteralPath $backup).Hash -ne $originalHash) {
            throw "Unrecognized backup at $backup. Preserve it before continuing."
        }
    }
}

if ($Restore) {
    if ($hash -eq $originalHash) { Write-Host 'GVK already has its original assembly.'; return }
    if (!(Test-Path -LiteralPath $backup)) { throw "Missing original assembly backup at $backup." }
    if ($PSCmdlet.ShouldProcess($assembly, 'Restore the original GVK assembly')) {
        $temp = "$assembly.$([Guid]::NewGuid().ToString('N')).tmp"
        try {
            Copy-Item -LiteralPath $backup -Destination $temp
            [IO.File]::Replace($temp, $assembly, [NullString]::Value)
        } finally {
            if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
        }
        Write-Host 'Original GVK restored. Plugin startup commands now require the repair again.'
    }
    return
}

$bytes = [IO.File]::ReadAllBytes($assembly)
if ($hash -eq $originalHash) {
    # AllPlayerTrigger.NodeLabel passes the filename to the command delegate.
    # The plugin loader reads TexturedText.TransientGlow, which chat already sets.
    # Use ldelem.ref for both string reads, then dup/stsfld the command argument
    # before Invoke. The replacement keeps all branch and handler offsets intact.
    $il = [Convert]::FromHexString('110B169A6F7E0A000A110B179A2580DB2400040000')
    [Array]::Copy($il, 0, $bytes, 0xC461B, $il.Length)
    if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) -ne $patchedHash) {
        throw 'The staged patch does not match the expected result.'
    }
}

if (!$Install) {
    $stage = Join-Path $PSScriptRoot 'build\gvk-startup'
    if ($PSCmdlet.ShouldProcess($stage, 'Stage the startup repair')) {
        New-Item -ItemType Directory -Force -Path $stage | Out-Null
        $output = Join-Path $stage 'Assembly-CSharp.dll'
        $original = if ($hash -eq $originalHash) { $assembly } else { $backup }
        if (!(Test-Path -LiteralPath $original) -or (Get-FileHash -LiteralPath $original).Hash -ne $originalHash) {
            throw "Cannot package without the original GVK assembly at $original."
        }
        Copy-Item -LiteralPath $original -Destination "$output.before-gvk-startup" -Force
        [IO.File]::WriteAllBytes($output, $bytes)
        Write-Output $output
    }
    return
}

if ($hash -eq $originalHash -and $PSCmdlet.ShouldProcess($assembly, 'Apply the startup repair and save the original')) {
    $temp = "$assembly.$([Guid]::NewGuid().ToString('N')).tmp"
    try {
        [IO.File]::WriteAllBytes($temp, $bytes)
        # File.Replace saves the previous assembly as part of the replacement.
        if (Test-Path -LiteralPath $backup) { [IO.File]::Replace($temp, $assembly, [NullString]::Value) }
        else { [IO.File]::Replace($temp, $assembly, $backup) }
        Write-Host "Saved the original GVK assembly at $backup"
    } finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
    }
}
