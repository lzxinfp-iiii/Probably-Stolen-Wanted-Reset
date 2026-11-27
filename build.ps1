<#
.SYNOPSIS
  Builds (and optionally installs) the Wanted Character Reset mod for Probably Stolen.

.PARAMETER GameDir
  Path to the game install folder (the one containing Probably Stolen.exe).
  Defaults to the standard Steam path.

.PARAMETER Install
  Copies manifest.xml and the built DLL into <GameDir>\Mods\wanted_reset\.

.EXAMPLE
  .\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Probably Stolen"
.EXAMPLE
  .\build.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Probably Stolen" -Install
#>
param(
    [string]$GameDir = "",
    [switch]$Install
)

$ErrorActionPreference = "Stop"

if ($GameDir -eq "") {
    $default = "C:\Program Files (x86)\Steam\steamapps\common\Probably Stolen"
    if (Test-Path -LiteralPath $default) {
        $GameDir = $default
    } else {
        throw "Game folder not found. Pass the game path: .\build.ps1 -GameDir 'D:\...\Probably Stolen'"
    }
}

$managed = Join-Path $GameDir "Probably Stolen_Data\Managed\Assembly-CSharp.dll"
if (-not (Test-Path -LiteralPath $managed)) {
    throw "Invalid game folder (Assembly-CSharp.dll not found): $GameDir"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root
try {
    dotnet build "$root\WantedReset.csproj" -c Release "-p:ProbablyStolenDir=$GameDir"
    if ($LASTEXITCODE -ne 0) { throw "Build failed." }

    if ($Install) {
        $dst = Join-Path $GameDir "Mods\wanted_reset"
        New-Item -ItemType Directory -Force -Path $dst | Out-Null
        Copy-Item -LiteralPath "$root\manifest.xml" -Destination $dst -Force
        Copy-Item -LiteralPath "$root\bin\Release\netstandard2.1\WantedReset.dll" -Destination $dst -Force
        Write-Host "Installed to: $dst"
    }
} finally {
    Pop-Location
}
