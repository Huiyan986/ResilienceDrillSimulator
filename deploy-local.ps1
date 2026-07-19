<#
.SYNOPSIS
    Package and deploy ResilienceDrillSimulator to the local Service Fabric cluster.

.DESCRIPTION
    Flow:
      1. Run MSBuild 'Package' target on the .sfproj to produce the app package.
      2. Connect to the local cluster (localhost:19000) and load the SF SDK module.
      3. Default: remove existing app instance and unregister old type (clean redeploy).
         -Upgrade: keep the existing app and perform a monitored rolling upgrade.
      4. Publish via Publish-New / Publish-Upgraded ServiceFabricApplication.

.EXAMPLE
    .\deploy-local.ps1
    .\deploy-local.ps1 -Configuration Release -SkipBuild
    .\deploy-local.ps1 -Upgrade
#>

[CmdletBinding()]
param(
    [string]$Configuration = "Debug",
    [string]$Platform = "x64",
    [string]$ApplicationName = "fabric:/ResilienceDrillSimulator",
    [string]$ApplicationTypeName = "ResilienceDrillSimulatorType",
    [string]$ApplicationTypeVersion = "1.0.0",
    [string]$ClusterEndpoint = "localhost:19000",
    [switch]$SkipBuild,
    # Rolling upgrade instead of clean redeploy. Requires bumped manifest Versions.
    [switch]$Upgrade,
    # Path to the SDK helper module (Publish-New/Upgraded ServiceFabricApplication).
    [string]$SdkModule = "$env:ProgramFiles\Microsoft SDKs\Service Fabric\Tools\PSModule\ServiceFabricSDK\ServiceFabricSDK.psm1"
)

$ErrorActionPreference = "Stop"
$repoRoot = $PSScriptRoot

# Key paths
$sfproj  = Join-Path $repoRoot "ResilienceDrillSimulator\ResilienceDrillSimulator.sfproj"
$pkgPath = Join-Path $repoRoot "ResilienceDrillSimulator\pkg\$Configuration"
$msbuild = "C:\Program Files\Microsoft Visual Studio\18\Enterprise\MSBuild\Current\Bin\MSBuild.exe"

function Write-Step($msg) { Write-Host "`n=== $msg ===" -ForegroundColor Cyan }

# --- 1) Package ---
if (-not $SkipBuild) {
    Write-Step "Step 1/4: Packaging ($Configuration|$Platform)"
    if (-not (Test-Path $msbuild)) {
        throw "MSBuild not found: $msbuild (edit the `$msbuild path to match your VS install)"
    }
    & $msbuild $sfproj /t:Package /p:Configuration=$Configuration /p:Platform=$Platform /nologo /verbosity:minimal
    if ($LASTEXITCODE -ne 0) { throw "MSBuild package failed (exit $LASTEXITCODE)" }
} else {
    Write-Step "Step 1/4: Skipping build (-SkipBuild)"
}

if (-not (Test-Path $pkgPath)) { throw "Package directory not found: $pkgPath" }

# --- 2) Connect + load SDK module ---
Write-Step "Step 2/4: Connecting to cluster $ClusterEndpoint"
Import-Module ServiceFabric
Connect-ServiceFabricCluster $ClusterEndpoint | Out-Null
Write-Host "Connected." -ForegroundColor Green

if (-not (Test-Path $SdkModule)) {
    throw "SDK module not found: $SdkModule (pass -SdkModule with your SF SDK path)"
}
Import-Module $SdkModule

if ($Upgrade) {
    # ============ Rolling upgrade ============
    Write-Step "Step 3/4: Skipping cleanup (upgrade mode keeps existing app)"

    Write-Step "Step 4/4: Rolling upgrade"
    $existingApp = Get-ServiceFabricApplication -ApplicationName $ApplicationName -ErrorAction SilentlyContinue
    if (-not $existingApp) {
        throw "Upgrade requires an existing app, but $ApplicationName was not found. Run once without -Upgrade first."
    }

    # Monitored upgrade with auto-rollback. Requires manifest Version higher than the registered one.
    $upgradeParams = @{
        FailureAction                    = 'Rollback'
        Force                            = $true
        Monitored                        = $true
        UpgradeReplicaSetCheckTimeoutSec = 300
    }

    Publish-UpgradedServiceFabricApplication `
        -ApplicationPackagePath $pkgPath `
        -Action RegisterAndUpgrade `
        -UpgradeParameters $upgradeParams `
        -ApplicationParameter @{} `
        -UnregisterUnusedVersions
}
else {
    # ============ Clean redeploy (remove + create) ============
    Write-Step "Step 3/4: Removing existing app/type"

    $existingApp = Get-ServiceFabricApplication -ApplicationName $ApplicationName -ErrorAction SilentlyContinue
    if ($existingApp) {
        Write-Host "Removing existing application instance $ApplicationName ..." -ForegroundColor Yellow
        Remove-ServiceFabricApplication -ApplicationName $ApplicationName -Force -ErrorAction Stop
    } else {
        Write-Host "No existing application instance, skipping." -ForegroundColor Gray
    }

    $existingType = Get-ServiceFabricApplicationType -ApplicationTypeName $ApplicationTypeName -ErrorAction SilentlyContinue |
        Where-Object { $_.ApplicationTypeVersion -eq $ApplicationTypeVersion }
    if ($existingType) {
        Write-Host "Unregistering application type $ApplicationTypeName v$ApplicationTypeVersion ..." -ForegroundColor Yellow
        Unregister-ServiceFabricApplicationType -ApplicationTypeName $ApplicationTypeName `
            -ApplicationTypeVersion $ApplicationTypeVersion -Force -ErrorAction Stop
    } else {
        Write-Host "No matching application type version, skipping." -ForegroundColor Gray
    }

    Write-Step "Step 4/4: Deploying (fresh create)"
    Publish-NewServiceFabricApplication `
        -ApplicationPackagePath $pkgPath `
        -ApplicationName $ApplicationName `
        -Action RegisterAndCreate `
        -ApplicationParameter @{} `
        -OverwriteBehavior 'SameAppTypeAndVersion'
}

Write-Step "Done"
Get-ServiceFabricApplication -ApplicationName $ApplicationName
Write-Host "`nService Fabric Explorer: http://localhost:19080/Explorer" -ForegroundColor Cyan
Write-Host "FrontendService health:  http://localhost:8081/api/v1/health" -ForegroundColor Cyan