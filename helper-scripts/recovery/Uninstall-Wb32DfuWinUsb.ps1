# ====================================================================================================
#  HELPER SCRIPT  -  not one of the programs of this project (those are in src/)
#
#  Does:     removes the recovery USB driver binding and its certificate
#  Changes:  THIS PC (administrator rights)
#  Run:      powershell -ExecutionPolicy Bypass -File helper-scripts\recovery\Uninstall-Wb32DfuWinUsb.ps1
# ====================================================================================================

<#
.SYNOPSIS
    Removes the WinUSB binding for the WB32 ROM bootloader (342D:DFA0) and its local certificate.
    Must run as administrator.
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Please start this script in a PowerShell opened with "Run as administrator".'
}
$subject = 'CN=gmmk3-dynamic-lighting local WinUSB signing'

Write-Host '== Delete the driver package from the driver store'
$published = $null
foreach ($line in (& pnputil.exe /enum-drivers)) {
    if ($line -match '^\s*[^:]+:\s+(oem\d+\.inf)\s*$') { $published = $Matches[1] }
    elseif ($line -match ':\s+wb32dfuwinusb\.inf\s*$' -and $published) {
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
