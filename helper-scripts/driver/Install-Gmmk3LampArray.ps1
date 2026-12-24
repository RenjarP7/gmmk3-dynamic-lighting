# ====================================================================================================
#  HELPER SCRIPT  -  not one of the programs of this project (those are in src/)
#
#  Does:     signs the driver you built with a local certificate and installs it
#  Changes:  THIS PC: driver, virtual device, trusted certificate (administrator rights)
#  Run:      powershell -ExecutionPolicy Bypass -File helper-scripts\driver\Install-Gmmk3LampArray.ps1
# ====================================================================================================

<#
.SYNOPSIS
    Installs the GMMK 3 LampArray UMDF2 driver with a LOCAL self-signed certificate.
    Secure Boot, test signing and memory integrity stay untouched.

.DESCRIPTION
    Must run as administrator. Steps:
      1. copy Gmmk3LampArray.dll + .inf from the build output into build\driver-package
      2. create a code-signing certificate (CurrentUser\My, 10 years), sign the DLL, create the catalog (Inf2Cat),
         sign the catalog
      3. trust the certificate: LocalMachine\Root + LocalMachine\TrustedPublisher (public part only)
      4. DELETE the private key, so nothing else can ever be signed with this trusted certificate
      5. pnputil /add-driver, create the virtual device Root\Gmmk3LampArray and install the driver on it
    Undo everything with Uninstall-Gmmk3LampArray.ps1.
#>
[CmdletBinding()]
param([ValidateSet('Release', 'Debug')][string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Please start this script in a PowerShell opened with "Run as administrator".'
}

$repo = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$build = Join-Path $repo "build\driver\$Configuration"
$package = Join-Path $repo 'build\driver-package'
# newest installed Windows Kit that has both tools (signtool: SDK, Inf2Cat: WDK)
$kit = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Directory -Filter '10.*' -ErrorAction SilentlyContinue |
    Where-Object { (Test-Path "$($_.FullName)\x64\signtool.exe") -and (Test-Path "$($_.FullName)\x86\Inf2Cat.exe") } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1 -ExpandProperty FullName
if (-not $kit) { throw 'signtool.exe / Inf2Cat.exe not found (install the Windows SDK and WDK).' }
$signtool = Join-Path $kit 'x64\signtool.exe'
$inf2cat = Join-Path $kit 'x86\Inf2Cat.exe'
$hardwareId = 'Root\Gmmk3LampArray'
$subject = 'CN=gmmk3-dynamic-lighting local driver signing'

foreach ($f in @("$build\Gmmk3LampArray.dll", "$build\Gmmk3LampArray.inf", $signtool, $inf2cat)) {
    if (-not (Test-Path $f)) { throw "Not found: $f (run helper-scripts\build\Build-Driver.ps1 first)" }
}

# Re-runnable: if the device already exists, the driver is updated instead of creating a second device.
$deviceExists = [bool](Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue |
    Where-Object { $_.HardwareID -contains $hardwareId })
if ($deviceExists) { Write-Host 'Note: device exists -> the driver will be updated.' }

Write-Host '== 0. Remove old local certificates of this project'
foreach ($store in 'Cert:\LocalMachine\Root', 'Cert:\LocalMachine\TrustedPublisher', 'Cert:\CurrentUser\My') {
    Get-ChildItem $store -ErrorAction SilentlyContinue | Where-Object { $_.Subject -eq $subject } |
        ForEach-Object { Remove-Item $_.PSPath -ErrorAction SilentlyContinue }
}

Write-Host '== 1. Put the package together'
if (Test-Path $package) { Remove-Item $package -Recurse -Force }
New-Item -ItemType Directory $package | Out-Null
Copy-Item "$build\Gmmk3LampArray.dll", "$build\Gmmk3LampArray.inf" $package

Write-Host '== 2. Create the certificate and sign'
# RSA 4096 (widest driver-signing compatibility; ECDSA support in the driver/UMDF chain is not guaranteed),
# usable only for code signing (EKU), digital signature only, end entity (CA=false) - it can never issue other
# certificates, and the private key is deleted right after signing (step 4).
$cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subject -CertStoreLocation Cert:\CurrentUser\My `
    -HashAlgorithm sha256 -KeyAlgorithm RSA -KeyLength 4096 -KeyExportPolicy NonExportable `
    -KeyUsage DigitalSignature -TextExtension @('2.5.29.19={critical}{text}ca=0') -NotAfter (Get-Date).AddYears(10)
try {
    & $signtool sign /fd sha256 /sha1 $cert.Thumbprint /s My "$package\Gmmk3LampArray.dll"
    if ($LASTEXITCODE -ne 0) { throw 'signtool (DLL) failed' }
    & $inf2cat "/driver:$package" /os:10_NI_X64
    if ($LASTEXITCODE -ne 0) { throw 'Inf2Cat failed' }
    & $signtool sign /fd sha256 /sha1 $cert.Thumbprint /s My "$package\gmmk3lamparray.cat"
    if ($LASTEXITCODE -ne 0) { throw 'signtool (catalog) failed' }

    Write-Host '== 3. Trust the certificate (public part only)'
    $cer = Join-Path $package 'Gmmk3LampArray.cer'
    Export-Certificate -Cert $cert -FilePath $cer | Out-Null
    Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
    Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\TrustedPublisher | Out-Null
}
finally {
    Write-Host '== 4. Delete the private key'
    Remove-Item "Cert:\CurrentUser\My\$($cert.Thumbprint)" -DeleteKey
}

Write-Host '== 5. Install the driver and create the virtual device'
& pnputil.exe /add-driver "$package\Gmmk3LampArray.inf"
if ($LASTEXITCODE -ne 0) { throw 'pnputil /add-driver failed' }

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class Gmmk3RootDevice
{
    [StructLayout(LayoutKind.Sequential)]
    struct SP_DEVINFO_DATA { public int cbSize; public Guid ClassGuid; public int DevInst; public IntPtr Reserved; }

    [DllImport("setupapi.dll", SetLastError = true)]
    static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid classGuid, IntPtr hwndParent);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool SetupDiCreateDeviceInfoW(IntPtr set, string name, ref Guid classGuid, string description,
        IntPtr hwndParent, int flags, ref SP_DEVINFO_DATA data);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool SetupDiSetDeviceRegistryPropertyW(IntPtr set, ref SP_DEVINFO_DATA data, int property,
        byte[] buffer, int size);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiCallClassInstaller(int function, IntPtr set, ref SP_DEVINFO_DATA data);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("newdev.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool UpdateDriverForPlugAndPlayDevicesW(IntPtr hwnd, string hardwareId, string infPath,
        int flags, out bool rebootRequired);

    const int DICD_GENERATE_ID = 1, SPDRP_HARDWAREID = 1, DIF_REGISTERDEVICE = 0x19, INSTALLFLAG_FORCE = 1;

    public static bool Install(string hardwareId, string infPath, bool createDevice)
    {
        if (createDevice)
        {
            Guid hidClass = new Guid("745a17a0-74d3-11d0-b6fe-00a0c90f57da");
            IntPtr set = SetupDiCreateDeviceInfoList(ref hidClass, IntPtr.Zero);
            if (set == new IntPtr(-1)) throw new System.ComponentModel.Win32Exception();
            try
            {
                var data = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                if (!SetupDiCreateDeviceInfoW(set, "HIDClass", ref hidClass, null, IntPtr.Zero, DICD_GENERATE_ID, ref data))
                    throw new System.ComponentModel.Win32Exception();
                byte[] ids = System.Text.Encoding.Unicode.GetBytes(hardwareId + "\0\0");
                if (!SetupDiSetDeviceRegistryPropertyW(set, ref data, SPDRP_HARDWAREID, ids, ids.Length))
                    throw new System.ComponentModel.Win32Exception();
                if (!SetupDiCallClassInstaller(DIF_REGISTERDEVICE, set, ref data))
                    throw new System.ComponentModel.Win32Exception();
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }
        bool reboot;
        if (!UpdateDriverForPlugAndPlayDevicesW(IntPtr.Zero, hardwareId, infPath, INSTALLFLAG_FORCE, out reboot))
            throw new System.ComponentModel.Win32Exception();
        return reboot;
    }
}
'@
$reboot = [Gmmk3RootDevice]::Install($hardwareId, (Join-Path $package 'Gmmk3LampArray.inf'), -not $deviceExists)

Start-Sleep -Seconds 2
Get-PnpDevice -PresentOnly | Where-Object { $_.HardwareID -contains $hardwareId } |
    Format-Table Status, Class, FriendlyName, InstanceId -AutoSize
if ($reboot) { Write-Warning 'Windows reports: restart required.' }
Write-Host 'Done. Open Settings > Personalization > Dynamic Lighting.'
