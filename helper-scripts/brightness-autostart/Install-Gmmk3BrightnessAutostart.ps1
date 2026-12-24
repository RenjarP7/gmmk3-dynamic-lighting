# ====================================================================================================
#  HELPER SCRIPT  -  not one of the programs of this project (those are in src/)
#
#  Does:     starts Gmmk3Restore.exe automatically after you sign in
#  Changes:  THIS PC: one scheduled task or startup shortcut (no administrator rights)
#  Run:      powershell -ExecutionPolicy Bypass -File helper-scripts\brightness-autostart\Install-Gmmk3BrightnessAutostart.ps1 -Profile 1
# ====================================================================================================

<#
.SYNOPSIS
    Applies the stored brightness of the GMMK 3 automatically after every Windows start.

.DESCRIPTION
    Creates a scheduled task that starts Gmmk3Restore.exe when you sign in. This program
    has no window, waits for the keyboard and sends a profile commit (07 01), which applies the
    stored brightness again (firmware 0002 sets it to 100 % when USB restarts,
    see docs/custom-firmware.md).

    NO administrator rights needed - the task runs as the current user with normal rights.
    Gmmk3Restore.exe is built as a Windows program (WinExe), so NO window flashes up -
    without a PowerShell or VBScript wrapper.

    By default it uses the Task Scheduler. With -UseStartupFolder it creates a
    shortcut (.lnk) to the .exe in the user's startup folder instead (also without
    administrator rights and without a window).

.PARAMETER Profile
    The profile you use (1..3), default 1. The keyboard is switched to it at every sign-in.

.PARAMETER Layer
    The layer you use (1..3), default 1.

.PARAMETER DelaySeconds
    Delay after sign-in before the program starts (scheduled task only). Default 0
    (at once). Gmmk3Restore.exe itself waits until the keyboard is ready.

.PARAMETER ExePath
    Path to Gmmk3Restore.exe. Default: the release build in build\.

.PARAMETER UseStartupFolder
    Create a shortcut in the startup folder instead of a scheduled task.

.EXAMPLE
    .\Install-Gmmk3BrightnessAutostart.ps1 -Profile 1
    .\Install-Gmmk3BrightnessAutostart.ps1 -Profile 3
#>
[CmdletBinding()]
param(
    [ValidateRange(1, 3)][int]$Profile = 1,
    [ValidateRange(1, 3)][int]$Layer = 1,
    [int]$DelaySeconds = 0,
    [string]$ExePath,
    [switch]$UseStartupFolder
)

$ErrorActionPreference = 'Stop'
$TaskName = 'Gmmk3 Brightness Restore'

# --- find Gmmk3Restore.exe ---
if (-not $ExePath) {
    $ExePath = Join-Path $PSScriptRoot '..\..\build\dotnet\bin\Gmmk3Restore\release\Gmmk3Restore.exe'
}
$ExePath = [System.IO.Path]::GetFullPath($ExePath)
if (-not (Test-Path $ExePath)) {
    throw "Gmmk3Restore.exe not found at '$ExePath'. Build it first: dotnet build src\Gmmk3Restore -c Release"
}

# --- arguments for Gmmk3Restore.exe ---
$exeArgsStr = "--profile $Profile --layer $Layer"

if ($UseStartupFolder) {
    # shortcut (.lnk) to the windowless .exe - no window, no wrapper
    $startup = [Environment]::GetFolderPath('Startup')
    $lnk = Join-Path $startup 'Gmmk3 Brightness Restore.lnk'
    $wsh = New-Object -ComObject WScript.Shell
    $sc = $wsh.CreateShortcut($lnk)
    $sc.TargetPath = $ExePath
    $sc.Arguments = $exeArgsStr
    $sc.WorkingDirectory = Split-Path $ExePath
    $sc.Description = 'Restore the GMMK 3 brightness after sign-in'
    $sc.Save()
    # remove files of older versions
    foreach ($old in @('Gmmk3BrightnessRestore.vbs', 'Gmmk3BrightnessRestore.cmd')) {
        $p = Join-Path $startup $old
        if (Test-Path $p) { Remove-Item $p -Force }
    }
    Write-Host "Startup shortcut created: $lnk"
    Write-Host "To remove it, delete this file or run the uninstall script."
    return
}

# --- scheduled task (no administrator rights) ---
$action = New-ScheduledTaskAction -Execute $ExePath -Argument $exeArgsStr -WorkingDirectory (Split-Path $ExePath)
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME
if ($DelaySeconds -gt 0) { $trigger.Delay = ('PT{0}S' -f $DelaySeconds) }
$principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive -RunLevel Limited
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
    -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Minutes 5)

try {
    Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger `
        -Principal $principal -Settings $settings -Force -ErrorAction Stop | Out-Null
    Write-Host "Scheduled task '$TaskName' created (at sign-in, $(if ($DelaySeconds -gt 0){"$DelaySeconds s delay"} else {'no delay'}))."
    Write-Host "Profile $Profile, layer $Layer (the keyboard switches to it at every sign-in)"
    Write-Host "Program: $ExePath"
    Write-Host ""
    Write-Host "Test it now (sends 07 01 to the keyboard, writes its flash once):"
    Write-Host "  Start-ScheduledTask -TaskName '$TaskName'"
    Write-Host "Log: `$env:LOCALAPPDATA\Gmmk3\restore-brightness.log"
} catch {
    Write-Warning "Creating the scheduled task failed: $($_.Exception.Message)"
    Write-Host "Alternative without a scheduled task:"
    Write-Host "  .\Install-Gmmk3BrightnessAutostart.ps1 -Profile $Profile -Layer $Layer -UseStartupFolder"
    exit 2
}
