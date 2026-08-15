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
    # Replica set size for stateful services. Use 1 for a single-node local cluster,
    # 3 for a 5-node cluster.
    [int]$ReplicaSetSize = 1,
    # Partition count for the ReportStoreService (demonstrates SF partitioning).
    [int]$ReportPartitionCount = 3,
    # Rolling upgrade instead of clean redeploy. Requires bumped manifest Versions.
    [switch]$Upgrade,
    # New version to stamp across App + all ServiceManifests (Manifest/Code/Config).
    # Required for -Upgrade (SF needs a higher version than the registered one).
    [string]$NewVersion,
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

# Stamps $NewVersion across the packaged ApplicationManifest and every ServiceManifest
# (manifest Version + ServiceManifestRef versions + CodePackage + ConfigPackage), so a
# rolling upgrade always sees a version higher than the one currently registered.
function Set-ManifestVersions($version) {
    $appManifest = Join-Path $repoRoot "ResilienceDrillSimulator\ApplicationPackageRoot\ApplicationManifest.xml"
    $serviceManifests = @(
        (Join-Path $repoRoot "FrontendService\PackageRoot\ServiceManifest.xml"),
        (Join-Path $repoRoot "ClusterStoreService\PackageRoot\ServiceManifest.xml"),
        (Join-Path $repoRoot "ReportStoreService\PackageRoot\ServiceManifest.xml")
    )

    Write-Host "Stamping version $version across manifests ..." -ForegroundColor Green

    # ApplicationManifest: ApplicationTypeVersion + all ServiceManifestRef versions.
    $appXml = Get-Content $appManifest -Raw
    $appXml = [regex]::Replace($appXml, 'ApplicationTypeVersion="[^"]*"', "ApplicationTypeVersion=""$version""")
    $appXml = [regex]::Replace($appXml, 'ServiceManifestVersion="[^"]*"', "ServiceManifestVersion=""$version""")
    Set-Content $appManifest $appXml -NoNewline

    # Each ServiceManifest: root Version + CodePackage Version + ConfigPackage Version.
    foreach ($sm in $serviceManifests) {
        $xml = Get-Content $sm -Raw
        $xml = [regex]::Replace($xml, 'Version="[^"]*"', "Version=""$version""")
        Set-Content $sm $xml -NoNewline
    }
}

# --- 0) Stamp versions (upgrade) ---
if ($NewVersion) {
    Write-Step "Step 0: Stamping manifest versions -> $NewVersion"
    Set-ManifestVersions $NewVersion
    $ApplicationTypeVersion = $NewVersion
}
elseif ($Upgrade) {
    throw "-Upgrade requires -NewVersion (e.g. -Upgrade -NewVersion 1.0.1) so SF sees a higher version."
}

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
        # Health policy: observe each UD for stability before advancing; retry window
        # and initial wait give health checks time to settle. Rolls back if unhealthy.
        HealthCheckStableDurationSec     = 30
        HealthCheckRetryTimeoutSec       = 120
        HealthCheckWaitDurationSec       = 10
        UpgradeDomainTimeoutSec          = 600
        UpgradeTimeoutSec                = 3000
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

# --- 5) Ensure service instances exist ---
# The app's services are defined in StartupServices.xml (VS F5 path). The command-line
# Publish-NewServiceFabricApplication does NOT process StartupServices.xml, and the
# ApplicationManifest has no <DefaultServices> (removed to avoid packaging conflicts),
# so we create the services here explicitly. Idempotent + single-replica for a 1-node
# local cluster (StartupServices.xml uses TargetReplicaSetSize=3, which never converges
# on a single node).
Write-Step "Step 5/5: Ensuring service instances"

function Ensure-StatelessService($serviceName, $serviceTypeName) {
    $svc = Get-ServiceFabricService -ApplicationName $ApplicationName -ServiceName $serviceName -ErrorAction SilentlyContinue
    if ($svc) {
        Write-Host "Service $serviceName already exists, skipping." -ForegroundColor Gray
        return
    }
    Write-Host "Creating stateless service $serviceName ..." -ForegroundColor Green
    New-ServiceFabricService `
        -ApplicationName $ApplicationName `
        -ServiceName $serviceName `
        -ServiceTypeName $serviceTypeName `
        -Stateless `
        -PartitionSchemeSingleton `
        -InstanceCount -1
}

function Ensure-StatefulService($serviceName, $serviceTypeName, $partitionCount = 1) {
    $svc = Get-ServiceFabricService -ApplicationName $ApplicationName -ServiceName $serviceName -ErrorAction SilentlyContinue
    if ($svc) {
        Write-Host "Service $serviceName already exists, skipping." -ForegroundColor Gray
        return
    }
    Write-Host "Creating stateful service $serviceName ($partitionCount partition(s)) ..." -ForegroundColor Green
    New-ServiceFabricService `
        -ApplicationName $ApplicationName `
        -ServiceName $serviceName `
        -ServiceTypeName $serviceTypeName `
        -Stateful `
        -HasPersistedState `
        -PartitionSchemeUniformInt64 `
        -PartitionCount $partitionCount `
        -LowKey ([long]::MinValue) `
        -HighKey ([long]::MaxValue) `
        -TargetReplicaSetSize $ReplicaSetSize `
        -MinReplicaSetSize $ReplicaSetSize
}

Ensure-StatelessService "$ApplicationName/FrontendService"     "FrontendServiceType"
Ensure-StatefulService  "$ApplicationName/ClusterStoreService" "ClusterStoreServiceType" 1
Ensure-StatefulService  "$ApplicationName/ReportStoreService"  "ReportStoreServiceType"  $ReportPartitionCount

Write-Host "`n--- Services ---" -ForegroundColor Cyan
Get-ServiceFabricService -ApplicationName $ApplicationName |
    Select-Object ServiceName, ServiceStatus | Format-Table -Auto

Write-Host "`nService Fabric Explorer: http://localhost:19080/Explorer" -ForegroundColor Cyan
Write-Host "FrontendService health:  http://localhost:8081/api/v1/health" -ForegroundColor Cyan
Write-Host "Web UI:                  http://localhost:8081/" -ForegroundColor Cyan