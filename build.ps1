# Builds MaxFear.dll against your own copy of the game. Needs the .NET SDK and BepInEx 5.
param(
    [string]$GameDir = (Split-Path $PSScriptRoot -Parent)
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameDir 'COP BASTARD game_Data\Managed'
if (-not (Test-Path $managed)) { throw "Game not found. Run: .\build.ps1 -GameDir 'path to the COP BASTARD folder'" }

$dist = Join-Path $PSScriptRoot 'dist\BepInEx\plugins\MaxFear'
New-Item -ItemType Directory -Force $dist | Out-Null
$dll = Join-Path $dist 'MaxFear.dll'

$csc = Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Select-Object -Last 1
$refs = @(
    'mscorlib', 'netstandard', 'System', 'System.Core', 'UnityEngine', 'UnityEngine.CoreModule',
    'UnityEngine.AnimationModule', 'UnityEngine.AudioModule', 'UnityEngine.InputLegacyModule',
    'UnityEngine.ParticleSystemModule', 'UnityEngine.PhysicsModule',
    'Assembly-CSharp', 'Opsive.Shared', 'Opsive.UltimateCharacterController'
) | ForEach-Object { "-r:$managed\$_.dll" }
$refs += "-r:$GameDir\BepInEx\core\BepInEx.dll", "-r:$GameDir\BepInEx\core\0Harmony.dll"

& dotnet $csc.FullName -nologo -nostdlib -target:library -optimize -deterministic "-out:$dll" $refs (Get-ChildItem "$PSScriptRoot\src\*.cs").FullName
if ($LASTEXITCODE -ne 0) { throw "Build failed" }

Compress-Archive -Path (Join-Path $PSScriptRoot 'dist\BepInEx') -DestinationPath (Join-Path $PSScriptRoot 'MaxFear.zip') -Force

$plugins = Join-Path $GameDir 'BepInEx\plugins\MaxFear'
New-Item -ItemType Directory -Force $plugins | Out-Null
Copy-Item $dll $plugins -Force
Write-Host "Built MaxFear.zip and installed to $plugins"
