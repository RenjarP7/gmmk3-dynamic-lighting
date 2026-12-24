# ====================================================================================================
#  HELPER SCRIPT  -  not one of the programs of this project (those are in src/)
#
#  Does:     removes the brightness autostart again
#  Changes:  THIS PC: scheduled task and startup shortcut (no administrator rights)
#  Run:      powershell -ExecutionPolicy Bypass -File helper-scripts\brightness-autostart\Uninstall-Gmmk3BrightnessAutostart.ps1
# ====================================================================================================

<#
.SYNOPSIS
    Removes the brightness autostart of the GMMK 3 again.
.DESCRIPTION
    Deletes the scheduled task 'Gmmk3 Brightness Restore' and the startup shortcut, if there is one.
    No administrator rights needed.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$TaskName = 'Gmmk3 Brightness Restore'
$removed = $false

$task = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
if ($task) {
    Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
    Write-Host "Scheduled task '$TaskName' removed."
    $removed = $true
}

$startup = [Environment]::GetFolderPath('Startup')
foreach ($f in @(
        (Join-Path $startup 'Gmmk3 Brightness Restore.lnk'),   # current shortcut to the .exe
        (Join-Path $startup 'Gmmk3BrightnessRestore.vbs'),      # old VBScript starter
        (Join-Path $startup 'Gmmk3BrightnessRestore.cmd'),      # old .cmd starter
        (Join-Path $env:LOCALAPPDATA 'Gmmk3\Gmmk3BrightnessLauncher.vbs'))) {
    if (Test-Path $f) {
        Remove-Item $f -Force
        Write-Host "Startup file removed: $f"
        $removed = $true
    }
}

if (-not $removed) { Write-Host "Nothing found - it was not set up." }
