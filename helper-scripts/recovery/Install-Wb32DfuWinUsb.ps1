# ====================================================================================================
#  HELPER SCRIPT  -  not one of the programs of this project (those are in src/)
#
#  Does:     lets Gmmk3Tool talk to the keyboard's recovery mode (WinUSB)
#  Changes:  THIS PC: USB driver binding, trusted certificate (administrator rights)
#  Run:      powershell -ExecutionPolicy Bypass -File helper-scripts\recovery\Install-Wb32DfuWinUsb.ps1
# ====================================================================================================

<#
.SYNOPSIS
    Binds the inbox WinUSB driver to the WB32 ROM bootloader (USB\VID_342D&PID_DFA0, "WB Device in DFU Mode").
    Needed for the recovery commands of Gmmk3Tool (dfu-info, dfu-read, dfu-write). Secure Boot etc. stay untouched.

.DESCRIPTION
    Must run as administrator. The INF contains no driver files of its own (it only uses winusb.inf), but Windows
    still requires a signed catalog:
      1. create a code-signing certificate (RSA 4096, code signing only, CA=false, not exportable)
      2. Inf2Cat + sign the catalog
      3. trust the public certificate (LocalMachine\Root + TrustedPublisher)
      4. DELETE the private key
      5. pnputil /add-driver /install (binds immediately if the keyboard is in DFU mode)
    Undo with Uninstall-Wb32DfuWinUsb.ps1.
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Please start this script in a PowerShell opened with "Run as administrator".'
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$package = [System.IO.Path]::GetFullPath((Join-Path $root '..\..\build\recovery-package'))
# newest installed Windows Kit that has both tools (signtool: SDK, Inf2Cat: WDK)
$kit = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Directory -Filter '10.*' -ErrorAction SilentlyContinue |
    Where-Object { (Test-Path "$($_.FullName)\x64\signtool.exe") -and (Test-Path "$($_.FullName)\x86\Inf2Cat.exe") } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1 -ExpandProperty FullName
if (-not $kit) { throw 'signtool.exe / Inf2Cat.exe not found (install the Windows SDK and WDK).' }
$signtool = Join-Path $kit 'x64\signtool.exe'
$inf2cat = Join-Path $kit 'x86\Inf2Cat.exe'
$subject = 'CN=gmmk3-dynamic-lighting local WinUSB signing'

Write-Host '== 1. Put the package together'
if (Test-Path $package) { Remove-Item $package -Recurse -Force }
New-Item -ItemType Directory $package | Out-Null
Copy-Item (Join-Path $root 'Wb32DfuWinUsb.inf') $package

Write-Host '== 2. Create the certificate, create and sign the catalog'
$cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subject -CertStoreLocation Cert:\CurrentUser\My `
    -HashAlgorithm sha256 -KeyAlgorithm RSA -KeyLength 4096 -KeyExportPolicy NonExportable `
    -KeyUsage DigitalSignature -TextExtension @('2.5.29.19={critical}{text}ca=0') -NotAfter (Get-Date).AddYears(10)
try {
    & $inf2cat "/driver:$package" /os:10_NI_X64
    if ($LASTEXITCODE -ne 0) { throw 'Inf2Cat failed' }
    & $signtool sign /fd sha256 /sha1 $cert.Thumbprint /s My "$package\wb32dfuwinusb.cat"
    if ($LASTEXITCODE -ne 0) { throw 'signtool failed' }

    Write-Host '== 3. Trust the certificate (public part only)'
    $cer = Join-Path $package 'Wb32DfuWinUsb.cer'
    Export-Certificate -Cert $cert -FilePath $cer | Out-Null
    Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
    Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\TrustedPublisher | Out-Null
}
finally {
    Write-Host '== 4. Delete the private key'
    Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -DeleteKey
}

Write-Host '== 5. Install WinUSB for 342D:DFA0'
& pnputil.exe /add-driver "$package\Wb32DfuWinUsb.inf" /install
if ($LASTEXITCODE -ne 0 -and $LASTEXITCODE -ne 259) { throw "pnputil failed ($LASTEXITCODE)" }

Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -like 'USB\VID_342D&PID_DFA0*' } |
    Format-Table Status, Class, FriendlyName, InstanceId -AutoSize
Write-Host 'Done. Status OK = ready for "Gmmk3Tool dfu-info".'
