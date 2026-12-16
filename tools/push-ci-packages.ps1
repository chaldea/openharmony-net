[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Source,
    [string]$PackageDirectory = (Join-Path $PSScriptRoot '../artifacts/ci-packages')
)
$ErrorActionPreference = 'Stop'

# Resolve the entire staged set before publishing anything. NuGet on Windows
# failed to resolve a quoted, slash-separated wildcard from Git Bash.
$catalog = Get-Content -Raw (Join-Path $PSScriptRoot 'release-packages.json') | ConvertFrom-Json
$installer = 'Chaldea.OpenHarmony.Workload'
$ids = $catalog.packages | Where-Object { $_ -notlike '*.NativeAssets.HarmonyOS' -and $_ -ne $installer }
$packages = foreach ($id in @($ids) + $installer) {
    $path = Join-Path $PackageDirectory "$id.$Version.nupkg"
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing staged package: $path" }
    Get-Item -LiteralPath $path
}

$options = @()
if ($Source -eq 'GitHub') {
    if (!$env:GITHUB_TOKEN) { throw 'GITHUB_TOKEN is required to publish to GitHub Packages.' }
    $options = @('--api-key', $env:GITHUB_TOKEN, '--skip-duplicate')
}
# The installer is Miko's signal that all dependencies are available.
foreach ($package in $packages) {
    Write-Host "Pushing $($package.Name) to $Source"
    dotnet nuget push $package.FullName --source $Source @options
    if ($LASTEXITCODE -ne 0) { throw "NuGet push failed: $($package.Name)" }
}
