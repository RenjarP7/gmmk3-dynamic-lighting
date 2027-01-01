# ====================================================================================================
#  HELPER SCRIPT  -  not one of the programs of this project (those are in src/)
#
#  Does:     checks a firmware package and, only with -Update, flashes it with the official FWUpdate.exe
#  Changes:  nothing without -Update; with -Update: THE KEYBOARD'S FIRMWARE
#  Run:      powershell -ExecutionPolicy Bypass -File helper-scripts\firmware-update\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix
# ====================================================================================================

<#
.SYNOPSIS
    Firmware update for the GMMK 3 100% ISO wired without Glorious CORE.

.DESCRIPTION
    This script controls the official tool of the manufacturer
    (see docs/custom-firmware.md):

      1. It starts the official tool USB\FWUpdate.exe from the
         official firmware package (1.0.4_v0002_20240726_GMMK3_ISO_wired_100.zip).
      2. FWUpdate.exe opens a TCP server on 127.0.0.1:8124.
      3. The script sends "START" (answer "STARYOK" or "STARTOK").
      4. Then it asks "GETPROGRESS" every 500 ms until it gets
         "GETPROGRESSOK:PASS" (or 100 % 50 times).
      5. At the end it closes the FWUpdate.exe it started - but ONLY if the update is finished
         (PASS) or FWUpdate itself reported a failure. After an error or timeout,
         FWUpdate.exe stays open, so that a write is never interrupted.

    The flashing itself (switching to the bootloader, 2 KB blocks, checksum)
    is done by FWUpdate.exe - this script contains NO flash code of its own.

    Without -Update it only reads and shows what it found.
    A real update needs -Update AND a typed confirmation.
    Administrator rights are not needed.

.PARAMETER Variant
    original  = official Glorious package 0002 from vendor (default, also the way back from every other version)
    bugfix    = your build 0003 from build\firmware (fixes for brightness and light switch)
    lamparray = your build 0004 from build\firmware (the same fixes + Dynamic Lighting without a driver)
    custom    = your own selection from build\firmware (build_firmware.py --config or Gmmk3FirmwareBuilder)

.PARAMETER Update
    Really runs the update. Without this switch the script only checks.

.PARAMETER PackageDir
    Another folder with FWUpdate.exe, info.ini and the .bin. The checksums must be correct there too.

.PARAMETER AllowOwnBuild
    Only for bugfix/lamparray: also accepts a build whose checksum differs from the one in this script
    (other compiler version or changed source code), as long as it matches build\firmware\manifest.json.
    Such a build is not the tested one - run test_firmware.py first.

.PARAMETER Reinstall
    Allows flashing the version the keyboard already has. Needed after a new build, because its version number stays the same.

.PARAMETER Port
    TCP port on which FWUpdate.exe answers. Fixed in that program, change it only for debugging.

.EXAMPLE
    .\Start-Gmmk3FirmwareUpdate.ps1                 # only check (default)
.EXAMPLE
    .\Start-Gmmk3FirmwareUpdate.ps1 -Variant bugfix -Update      # flash 0003 (asks first)
.EXAMPLE
    .\Start-Gmmk3FirmwareUpdate.ps1 -Variant custom -Update      # flash your own selection
.EXAMPLE
    .\Start-Gmmk3FirmwareUpdate.ps1 -Update         # flash the original 0002, also the way back
#>
[CmdletBinding()]
param(
    [string]$PackageDir = '',
    [ValidateSet('original', 'bugfix', 'lamparray', 'custom')][string]$Variant = 'original',
    [switch]$Update,
    [switch]$AllowOwnBuild,
    [switch]$Reinstall,
    [int]$Port = 8124
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# All versions this script knows. The build is reproducible: the same source code and the same compiler
# (arm-none-eabi-gcc 14.2.1) always give the same checksum. If you change src/firmware-patch, LampArray.h, Lamps.g.h or
# build_firmware.py in a way that changes the .bin, update the values here (after test_firmware.py).
$FWUpdateSha256 = 'C06C9289720A7664843CCF16F5EAF9EF846E044410B66B745DE7B0FCE5AC897B'
$KnownFirmware = @{
    original  = @{
        Version = '0002'; Title = 'original from Glorious'; Folder = 'vendor'
        Bin = 'Gmmk3_Ditto_UK_Wired_104_V0002_20240726.bin'
        BinSha256 = '528500099FCD6B5EA20D563DE6577F742CE3452B433264FE160F418C05D2E15C'
        IniSha256 = '4C8C6D17F707E9B4FF3858BC9ECDC952CB2E9A554D84055208C541665EB40EF9'
    }
    bugfix    = @{
        Version = '0003'; Title = 'fixes for brightness and light switch'; Folder = 'build\firmware\bugfix\USB'
        Bin = 'Gmmk3_ISO_Wired_0003_bugfix.bin'
        BinSha256 = '1BA12624AC3550CC76024A167C18B5C89E5E298F105D69AE7DE7646E94D3C91A'
        IniSha256 = 'CFB6A21D1E6C9FB9F54C46AE240E06E24B0B8BC0BCCF610CFD3D7F8E56EB9873'
    }
    lamparray = @{
        Version = '0004'; Title = 'fixes + Dynamic Lighting'; Folder = 'build\firmware\lamparray\USB'
        Bin = 'Gmmk3_ISO_Wired_0004_lamparray.bin'
        BinSha256 = 'F42FBD3B6CD38ABE53304477A2BE50EF3DE733973552592B54C97AE40F3D1089'
        IniSha256 = 'EC7098C05D9B49031C6B450A52F1E5715F9928A5E8D2C9EA7011CA17A2990A27'
    }
}
$VersionNames = @{ '0001' = 'old original from Glorious' }
foreach ($v in $KnownFirmware.Values) { $VersionNames[$v.Version] = $v.Title }
$repo = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
# Your own selection: version, file and checksums are the ones the last build wrote to manifest.json
$customBuild = $null
$manifestPath = Join-Path $repo 'build\firmware\manifest.json'
if (Test-Path -LiteralPath $manifestPath) {
    $customBuild = (Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json).PSObject.Properties |
        Where-Object { $_.Name -eq 'custom' } | ForEach-Object { $_.Value }
}
if ($customBuild) {
    $KnownFirmware['custom'] = @{
        Version = $customBuild.version; Title = 'your own selection'; Folder = 'build\firmware\custom\USB'
        Bin = $customBuild.file; BinSha256 = $customBuild.sha256.($customBuild.file); IniSha256 = $customBuild.sha256.'info.ini'
    }
    if (-not $VersionNames.ContainsKey($customBuild.version)) { $VersionNames[$customBuild.version] = 'your own selection' }
}
elseif ($Variant -eq 'custom') { throw 'There is no custom build yet - first run build_firmware.py --config custom-firmware.json or Gmmk3FirmwareBuilder.' }
$fwInfo = $KnownFirmware[$Variant]
$TargetVersion = $fwInfo.Version
$hasLampArray = $Variant -eq 'lamparray' -or ($Variant -eq 'custom' -and $customBuild.config.dynamicLighting)
# WB32 ROM bootloader ("WB Device in DFU Mode"); the update must NOT be started in this mode
$RomDfuVid = '342D'; $RomDfuPid = 'DFA0'

function Read-InfoIni([string]$path) {
    $result = @{}
    foreach ($line in Get-Content -LiteralPath $path) {
        $t = $line.Trim()
        if ($t -match '^\s*([A-Z_]+)\s*=\s*(.*)$') { $result[$Matches[1]] = $Matches[2].Trim() }
    }
    return $result
}

function Get-UsbDevice([string]$vendorId, [string]$productId) {
    # only the composite device (without &MI_xx), only connected devices
    Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue |
        Where-Object { $_.InstanceId -like "USB\VID_$vendorId&PID_$productId\*" }
}

function Get-RevisionFromHardwareId($dev) {
    foreach ($hw in @($dev.HardwareID)) {
        if ($hw -match 'REV_([0-9A-Fa-f]{4})') { return $Matches[1].ToUpper() }
    }
    return $null
}

function Send-UpdaterCommand([string]$message, [int]$timeoutMs = 3000) {
    # a new TCP connection for every command, no line ending, then read the answer
    $client = New-Object System.Net.Sockets.TcpClient
    try {
        $connect = $client.BeginConnect('127.0.0.1', $Port, $null, $null)
        if (-not $connect.AsyncWaitHandle.WaitOne($timeoutMs)) { return 'ERROR:connect timeout' }
        $client.EndConnect($connect)
        $client.ReceiveTimeout = $timeoutMs
        $stream = $client.GetStream()
        $bytes = [System.Text.Encoding]::ASCII.GetBytes($message)
        $stream.Write($bytes, 0, $bytes.Length)
        $buffer = New-Object byte[] 512
        $n = $stream.Read($buffer, 0, $buffer.Length)
        return [System.Text.Encoding]::ASCII.GetString($buffer, 0, $n).TrimEnd([char]0)
    }
    catch { return "ERROR:$($_.Exception.Message)" }
    finally { $client.Close() }
}

# ---------------------------------------------------------------- Checks
if (-not $PackageDir) {
    $PackageDir = Join-Path $repo $fwInfo.Folder
    if (-not (Test-Path -LiteralPath $PackageDir)) {
        throw "Folder not found: $PackageDir - first $(if ($Variant -eq 'original') { 'read vendor/README.md' } else { 'run helper-scripts/build/build_firmware.py' })."
    }
}
$PackageDir = (Resolve-Path -LiteralPath $PackageDir).Path
$exe = Join-Path $PackageDir 'FWUpdate.exe'
$ini = Join-Path $PackageDir 'info.ini'
foreach ($f in @($exe, $ini)) { if (-not (Test-Path -LiteralPath $f)) { throw "File not found: $f" } }

$cfg = Read-InfoIni $ini
$bin = Join-Path $PackageDir ($cfg['FWFILE'] + '.bin')
if (-not (Test-Path -LiteralPath $bin)) { throw "Firmware file not found: $bin" }

$fw = [System.IO.File]::ReadAllBytes($bin)
$sum = 0; foreach ($b in $fw) { $sum += $b }
$blocks = [math]::Floor($fw.Length / 2048) + 1

Write-Host "=== Firmware package ===" -ForegroundColor Cyan
Write-Host ("Variant         : {0}, version {1} ({2})" -f $Variant, $TargetVersion, $fwInfo.Title)
Write-Host ("Folder          : {0}" -f $PackageDir)
Write-Host ("Firmware        : {0} ({1} bytes, {2} blocks of 2048 bytes, byte sum 0x{3:X})" -f (Split-Path $bin -Leaf), $fw.Length, $blocks, $sum)
Write-Host ("Normal mode     : VID {0} PID {1}, feature report ID {2}" -f $cfg['VID'], $cfg['PID'], $cfg['REPORTID'])
Write-Host ("Bootloader      : VID {0} PID {1}, feature report ID {2}" -f $cfg['VID_BOOTLOADER'], $cfg['PID_BOOTLOADER'], $cfg['REPORTID_BOOTLOADER'])

$hashOk = $true
$ownBuild = $false
if ((Split-Path $bin -Leaf) -ne $fwInfo.Bin) {
    $hashOk = $false
    Write-Warning "FWFILE in info.ini points to '$(Split-Path $bin -Leaf)', expected '$($fwInfo.Bin)'."
}
foreach ($item in @(@($bin, $fwInfo.BinSha256), @($exe, $FWUpdateSha256), @($ini, $fwInfo.IniSha256))) {
    $name = Split-Path $item[0] -Leaf
    $h = (Get-FileHash -LiteralPath $item[0] -Algorithm SHA256).Hash
    if ($h -eq $item[1]) { Write-Host ("SHA256 {0,-45}: OK ({1})" -f $name, $(if ($Variant -eq 'custom' -and $item[0] -ne $exe) { 'same as in manifest.json' } else { 'known file' })); continue }
    Write-Host ("SHA256 {0,-45}: DIFFERENT" -f $name) -ForegroundColor Red
    Write-Host ("    expected {0}`n    found    {1}" -f $item[1], $h)
    if ($item[0] -eq $bin -and $Variant -eq 'custom') { Write-Warning 'Does not match manifest.json: the file is damaged or was changed. Build it again.' }
    elseif ($item[0] -eq $bin -and $Variant -ne 'original') {
        # either your own build with another compiler or source code (then manifest.json has the same value) or a damaged file
        $built = $null
        if (Test-Path -LiteralPath $manifestPath) { $built = (Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json).$Variant.sha256.($fwInfo.Bin) }
        if ($h -eq $built) {
            if ($AllowOwnBuild) { $ownBuild = $true; Write-Warning 'Your own build, NOT the tested one (matches manifest.json), allowed by -AllowOwnBuild.'; continue }
            Write-Warning 'Matches manifest.json: probably another compiler version or changed source code. See -AllowOwnBuild.'
        }
        else { Write-Warning 'Does not match manifest.json either: the file is damaged or was changed. Build it again.' }
    }
    $hashOk = $false
}
if ($Variant -eq 'custom') {
    Write-Host "Selected        :" ($customBuild.config | ConvertTo-Json -Compress -Depth 5)
    Write-Warning 'Your own selection. Nobody has tried exactly this firmware on a keyboard - run test_firmware.py custom first.'
}
# values in info.ini that a safe update depends on (see docs/custom-firmware.md)
$iniOk = ($cfg['VID'] -eq '342d' -and $cfg['PID'] -eq 'e3d1' -and $cfg['VID_BOOTLOADER'] -eq '2442' -and
          $cfg['PID_BOOTLOADER'] -eq 'B065' -and $cfg['SETDEFAULT'] -eq '00')
Write-Host ("info.ini        : {0}" -f $(if ($iniOk) { 'OK (SETDEFAULT=00: no factory reset after the update)' } else { 'UNEXPECTED VALUES' }))
if (-not $iniOk) { $hashOk = $false }

Write-Host ""
Write-Host "=== Connected devices ===" -ForegroundColor Cyan
$normal = @(Get-UsbDevice $cfg['VID'] $cfg['PID'])
$boot   = @(Get-UsbDevice $cfg['VID_BOOTLOADER'] $cfg['PID_BOOTLOADER'])
$romDfu = @(Get-UsbDevice $RomDfuVid $RomDfuPid)
foreach ($d in $romDfu) { Write-Warning ("The keyboard is in the WB32 ROM bootloader ({0}). Unplug it and plug it in again without holding any keys." -f $d.InstanceId) }
foreach ($d in $normal) {
    $rev = Get-RevisionFromHardwareId $d
    Write-Host ("GMMK 3 (normal) : {0}  Firmware {1} ({2})" -f $d.InstanceId, $rev, $(if ($rev -and $VersionNames.ContainsKey($rev)) { $VersionNames[$rev] } else { 'unknown' }))
}
foreach ($d in $boot)   { Write-Host ("GMMK 3 BOOTLOADER: {0}  (an earlier update was not finished; CONTINUEUPDATE={1})" -f $d.InstanceId, $cfg['CONTINUEUPDATE']) }
if ($normal.Count -eq 0 -and $boot.Count -eq 0) { Write-Warning "No GMMK 3 (342D:E3D1) and no bootloader found." }
# driver + firmware with Dynamic Lighting = two LampArrays for the same LEDs
$driverPresent = $hasLampArray -and
    [bool](Get-PnpDevice -PresentOnly -ErrorAction SilentlyContinue | Where-Object { $_.HardwareID -contains 'Root\Gmmk3LampArray' })
if ($driverPresent) { Write-Warning 'The Dynamic Lighting driver is still installed. Remove it before you flash this firmware: helper-scripts\driver\Uninstall-Gmmk3LampArray.ps1 (as administrator).' }
if ($normal.Count -gt 1) { Write-Warning "More than one GMMK 3 found - please connect only one keyboard." }

if (-not $Update) {
    Write-Host ""
    if ($hashOk) { Write-Host "Package OK$(if ($ownBuild) { ' (your own build)' })." -ForegroundColor Green }
    else { Write-Host "Package NOT OK, -Update would stop." -ForegroundColor Red }
    Write-Host "Check only, nothing changed. Add -Update for the real update." -ForegroundColor Yellow
    return
}

# ---------------------------------------------------------------- Update
if (-not $hashOk) { throw "The package does not have the expected checksums or values - stopped, nothing was changed." }
if ($driverPresent) { throw 'Remove the Dynamic Lighting driver first (helper-scripts\driver\Uninstall-Gmmk3LampArray.ps1).' }
$oldRevision = ''
if ($romDfu.Count -ne 0) { throw "The keyboard is in the WB32 ROM bootloader (342D:DFA0) - stopped." }
if (($normal.Count + $boot.Count) -ne 1) { throw "Exactly one GMMK 3 (or its bootloader) must be connected." }
foreach ($d in $normal) {
    $rev = Get-RevisionFromHardwareId $d
    if ($rev -eq $TargetVersion -and -not $Reinstall) { throw "The keyboard already has firmware $TargetVersion - no update needed. Add -Reinstall to write it again, for example after a new build." }
    if (-not $rev) { throw 'The firmware version of the keyboard could not be read - stopped.' }
    if (-not $VersionNames.ContainsKey($rev)) {
        Write-Warning ("The keyboard has firmware $rev, which this script does not know. That is fine if it is an earlier build of your own. " +
            'If Glorious published it, cancel: this script was not checked with it.')
    }
    if ($rev -eq '0001' -and $Variant -ne 'original') { throw 'Update to the original 0002 first (standby times, see docs/custom-firmware.md).' }
    $oldRevision = $rev
}
if (Get-Process -Name 'FWUpdate', 'Glorious Core', 'Gmmk3Tool', 'Gmmk3Restore' -ErrorAction SilentlyContinue) {
    throw "FWUpdate.exe, Glorious Core, Gmmk3Tool or Gmmk3Restore is running - please close it first (also in the notification area)."
}

Write-Host ""
Write-Host "WARNING: Do NOT unplug the keyboard or switch off the PC during the update." -ForegroundColor Red
Write-Host "You still need the keyboard for the input below; after that it does not react for about a minute." -ForegroundColor Red
if ($Variant -ne 'original') {
    Write-Host "CUSTOM FIRMWARE ($Variant), at your own risk. Check the way back first: docs/custom-firmware.md" -ForegroundColor Red
}
$answer = Read-Host "Type 'UPDATE' to start"
if ($answer -cne 'UPDATE') { Write-Host "Cancelled."; return }

$proc = $null
$finished = $false      # true = FWUpdate.exe is done (PASS, 100 % or a failure it reported itself)
try {
    # up to 15 attempts: wait 1 s, start FWUpdate.exe, wait 1 s, send START
    $start = ''
    for ($try = 1; $try -le 15 -and $start -notin @('STARTOK', 'STARYOK'); $try++) {
        Start-Sleep -Seconds 1
        $proc = Start-Process -FilePath $exe -WorkingDirectory $PackageDir -PassThru
        Start-Sleep -Seconds 1
        $start = Send-UpdaterCommand 'START' 10000
        Write-Host ("Start attempt {0}: {1}" -f $try, $start)
        if ($start -notin @('STARTOK', 'STARYOK')) {
            # If the keyboard is in the bootloader anyway, FWUpdate.exe has begun the update
            # (only the answer was lost) - then do NOT end the process, keep watching it.
            if (@(Get-UsbDevice $cfg['VID_BOOTLOADER'] $cfg['PID_BOOTLOADER']).Count -gt 0 -and -not $proc.HasExited) {
                Write-Warning "START was not confirmed, but the keyboard is already in the bootloader - FWUpdate.exe keeps running."
                $start = 'STARTOK'
                break
            }
            if (-not $proc.HasExited) { Stop-Process -Id $proc.Id -Force }
            $proc = $null
            if ($start -like 'STARTING:Device Not Found*') { $finished = $true; throw "FWUpdate.exe does not find the keyboard." }
        }
    }
    if ($start -notin @('STARTOK', 'STARYOK')) { $finished = $true; throw "FWUpdate.exe did not confirm START." }

    Start-Sleep -Seconds 2
    $count100 = 0
    $deadline = (Get-Date).AddMinutes(10)
    $notFoundSince = $null
    while ($true) {
        Start-Sleep -Milliseconds 500
        $progress = Send-UpdaterCommand 'GETPROGRESS'
        if ($progress -eq 'GETPROGRESSOK:PASS') { $finished = $true; Write-Host ""; Write-Host "Update successful (PASS)." -ForegroundColor Green; break }
        if ($progress -like 'GETPROGRESSOK:FAIL*') { $finished = $true; throw "Update failed: $progress" }
        if ($progress -like '*actively refused*' -or $progress -like 'ERROR:*') {
            if ($proc.HasExited) { $finished = $true; throw "FWUpdate.exe has ended: $progress" }
            Write-Warning $progress
        }
        elseif ($progress -eq 'GETPROGRESSOK:100') {
            $count100++
            if ($count100 -gt 50) { $finished = $true; Write-Host ""; Write-Host "100 % reached." -ForegroundColor Green; break }
        }
        if ($progress -like '*Device Not Found*') {
            if (-not $notFoundSince) { $notFoundSince = Get-Date }
            if (((Get-Date) - $notFoundSince).TotalSeconds -gt 60) { throw "FWUpdate.exe has not found the keyboard for 60 s." }
        }
        else { $notFoundSince = $null }
        if ((Get-Date) -gt $deadline) { throw "Not finished after 10 minutes." }
        Write-Host ("`r{0}      " -f $progress) -NoNewline
    }
}
finally {
    if ($proc -and -not $proc.HasExited) {
        if ($finished) { Stop-Process -Id $proc.Id -Force }
        else {
            Write-Host ""
            Write-Warning ("FWUpdate.exe (PID {0}) stays open on purpose, so that no write is interrupted. " -f $proc.Id +
                "Watch its window and close it only when it reports success or failure. If the keyboard stays in the bootloader " +
                "(2442:B065), start this script again with -Update afterwards (CONTINUEUPDATE=01).")
        }
    }
}

$after = @()
for ($i = 0; $i -lt 30 -and $after.Count -eq 0; $i++) { Start-Sleep -Seconds 1; $after = @(Get-UsbDevice $cfg['VID'] $cfg['PID']) }
foreach ($d in $after) {
    $rev = Get-RevisionFromHardwareId $d
    if ($rev -eq $TargetVersion) { Write-Host ("New firmware version: {0} ({1})" -f $rev, $fwInfo.Title) -ForegroundColor Green }
    else { Write-Warning "The keyboard reports version $rev instead of $TargetVersion." }
}
if ($after.Count -gt 0 -and $oldRevision -in @('', '0001')) {
    Write-Host "Next step: set the standby times (0002 reads them from an area that 0001 filled with 0):" -ForegroundColor Yellow
    Write-Host "  Gmmk3Tool standby --minutes 255 --send" -ForegroundColor Yellow
}
if ($after.Count -eq 0) {
    Write-Warning "The keyboard is not back in normal mode yet. Wait a moment; if it stays in the bootloader (2442:B065), start this script again with -Update (CONTINUEUPDATE=01 continues the update)."
}
