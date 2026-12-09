# Compile le plugin et prépare le dossier à copier dans le répertoire "plugins" du serveur Jellyfin.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$version = '1.3.0.0'
$out = Join-Path $root "dist\SmartRating_$version"

dotnet test (Join-Path $root 'Jellyfin.Plugin.SmartRating.Tests')
if ($LASTEXITCODE -ne 0) { throw 'Les tests ont échoué' }

dotnet publish (Join-Path $root 'Jellyfin.Plugin.SmartRating') -c Release -o (Join-Path $root 'dist\publish')
if ($LASTEXITCODE -ne 0) { throw 'La compilation a échoué' }

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item (Join-Path $root 'dist\publish\Jellyfin.Plugin.SmartRating.dll') $out

$meta = [ordered]@{
    category    = 'Metadata'
    changelog   = 'Library selection, catalog image and release notes.'
    description = 'Classification parentale calculée à partir de plusieurs pays (médiane FR/DE/US/GB).'
    guid        = '8f3b6c2e-4d1a-4e7b-9c5f-2a6d8e1b7c34'
    name        = 'Smart Rating'
    overview    = 'Classification parentale calculée à partir de plusieurs pays'
    owner       = 'MarvinBost'
    targetAbi   = '12.2.0.0'
    timestamp   = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    version     = $version
    status      = 'Active'
    autoUpdate  = $false
    assemblies  = @('Jellyfin.Plugin.SmartRating.dll')
}
$json = $meta | ConvertTo-Json
[System.IO.File]::WriteAllText((Join-Path $out 'meta.json'), $json, (New-Object System.Text.UTF8Encoding($false)))

Compress-Archive -Path "$out\*" -DestinationPath (Join-Path $root "dist\SmartRating_$version.zip") -Force
Write-Host "Plugin prêt : $out"
