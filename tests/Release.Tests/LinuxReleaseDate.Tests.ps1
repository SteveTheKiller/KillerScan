# About shows the release date on both platforms, so the Linux build must bake in the one KillerScan.csproj states.
[CmdletBinding()]
param([string]$ScratchRoot)

$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
[xml]$app = Get-Content -LiteralPath (Join-Path $repo 'KillerScan.csproj') -Raw
$expected = $app.SelectSingleNode('/Project/PropertyGroup/ReleaseDate').InnerText
$items = & dotnet msbuild (Join-Path $repo 'Linux\KillerScan.Linux.csproj') -getItem:AssemblyMetadata | Out-String | ConvertFrom-Json
$actual = @($items.Items.AssemblyMetadata | Where-Object Identity -eq 'ReleaseDate')[0].Value
if ($actual -ne $expected) { throw "The Linux build's release date is '$actual' but KillerScan.csproj says '$expected'." }
Write-Output "PASS: the Linux build shows the release date $expected."
