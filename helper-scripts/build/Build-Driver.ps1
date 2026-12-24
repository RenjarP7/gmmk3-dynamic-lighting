# ====================================================================================================
#  HELPER SCRIPT  -  not one of the programs of this project (those are in src/)
#
#  Does:     builds the Dynamic Lighting driver and its lamp table
#  Changes:  only the folder build/ and src/Gmmk3LampArray/Lamps.g.h (installs nothing)
#  Run:      powershell -ExecutionPolicy Bypass -File helper-scripts\build\Build-Driver.ps1
# ====================================================================================================

<#
.SYNOPSIS
    Builds the UMDF2 LampArray driver (no admin rights needed, nothing is installed).
    1. regenerates src\Gmmk3LampArray\Lamps.g.h from the layout (Gmmk3Tool gen-lamps)
    2. builds Gmmk3LampArray.dll + .inf with MSBuild (WDK toolset WindowsUserModeDriver10.0)
#>
[CmdletBinding()]
param([ValidateSet('Release', 'Debug')][string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$repo = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (-not (Test-Path $vswhere)) { throw 'Visual Studio 2022 with the WDK is needed (vswhere.exe not found).' }
$msbuild = & $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\amd64\MSBuild.exe' | Select-Object -First 1
if (-not $msbuild) { throw 'MSBuild not found (install Visual Studio 2022 with C++ and the WDK).' }

Write-Host '== Generate the lamp table'
& dotnet build (Join-Path $repo 'src\Gmmk3Tool') -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Gmmk3Tool could not be built' }
& (Join-Path $repo 'build\dotnet\bin\Gmmk3Tool\release\Gmmk3Tool.exe') gen-lamps (Join-Path $repo 'src\Gmmk3LampArray\Lamps.g.h')
if ($LASTEXITCODE -ne 0) { throw 'gen-lamps failed' }

Write-Host '== Build the driver'
& $msbuild (Join-Path $repo 'src\Gmmk3LampArray\Gmmk3LampArray.vcxproj') "-p:Configuration=$Configuration" -p:Platform=x64 -nologo -v:m
if ($LASTEXITCODE -ne 0) { throw 'MSBuild failed' }
Write-Host "done: $(Join-Path $repo "build\driver\$Configuration")"
