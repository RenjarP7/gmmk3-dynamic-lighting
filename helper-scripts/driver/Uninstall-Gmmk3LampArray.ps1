# ====================================================================================================
#  HELPER SCRIPT  -  not one of the programs of this project (those are in src/)
#
#  Does:     removes the Dynamic Lighting driver, its device and its certificate
#  Changes:  THIS PC (administrator rights)
#  Run:      powershell -ExecutionPolicy Bypass -File helper-scripts\driver\Uninstall-Gmmk3LampArray.ps1
# ====================================================================================================

<#
.SYNOPSIS
    Removes everything Install-Gmmk3LampArray.ps1 created: the virtual device, the driver package in the
    driver store and the local certificate in LocalMachine\Root and LocalMachine\TrustedPublisher.
    Must run as administrator.
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Please start this script in a PowerShell opened with "Run as administrator".'
}
$hardwareId = 'Root\Gmmk3LampArray'
$subject = 'CN=gmmk3-dynamic-lighting local driver signing'

Write-Host '== Remove the virtual device'
Get-PnpDevice -ErrorAction SilentlyContinue | Where-Object { $_.HardwareID -contains $hardwareId } | ForEach-Object {
    & pnputil.exe /remove-device $_.InstanceId
}

Write-Host '== Delete the driver package from the driver store'
$published = $null
foreach ($line in (& pnputil.exe /enum-drivers)) {
    if ($line -match '^\s*[^:]+:\s+(oem\d+\.inf)\s*$') { $published = $Matches[1] }
    elseif ($line -match ':\s+gmmk3lamparray\.inf\s*$' -and $published) {
        & pnputil.exe /delete-driver $published /uninstall /force
        $published = $null
    }
}

Write-Host '== Remove the local certificate'
foreach ($store in 'Cert:\LocalMachine\Root', 'Cert:\LocalMachine\TrustedPublisher', 'Cert:\CurrentUser\My') {
    Get-ChildItem $store | Where-Object { $_.Subject -eq $subject } | ForEach-Object {
        Write-Host "  $store\$($_.Thumbprint)"
        Remove-Item $_.PSPath
    }
}
Write-Host 'Done.'
