param(
    [string]$Destination = (Join-Path $PSScriptRoot "..\vendor\mixxx")
)

$ErrorActionPreference = "Stop"
$Destination = [System.IO.Path]::GetFullPath($Destination)
$Parent = Split-Path -Parent $Destination

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    throw "Git for Windows is required. Install Git, then run this script again."
}

if (Test-Path $Destination) {
    throw "Destination already exists: $Destination. Choose another -Destination or remove that folder first."
}

New-Item -ItemType Directory -Force -Path $Parent | Out-Null
Write-Host "Downloading official Mixxx 2.6 source into: $Destination"
git clone --branch 2.6 --depth 1 https://github.com/mixxxdj/mixxx.git $Destination
if ($LASTEXITCODE -ne 0) { throw "Git clone failed." }

Write-Host "Source downloaded. Next, follow the official Windows build guide:"
Write-Host "https://github.com/mixxxdj/mixxx/wiki/Compiling-On-Windows"
Write-Host "The Windows build requires Visual Studio 2022 C++ tools and Mixxx dependencies."
