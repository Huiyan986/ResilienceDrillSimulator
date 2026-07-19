<#
.SYNOPSIS
	一键把 ResilienceDrillSimulator 应用打包并部署到本地 Service Fabric 集群。

.DESCRIPTION
	流程:
	  1. 用 MSBuild 对 .sfproj 执行 Package 目标,生成应用包
	  2. 连接本地集群 (localhost:19000)
	  3. 若集群里已存在同名应用/同版本类型,先删除并反注册(方便开发阶段重复部署)
	  4. 调用 SDK 的 Deploy-FabricApplication.ps1 完成 copy -> register -> create

.EXAMPLE
	.\deploy-local.ps1
	.\deploy-local.ps1 -Configuration Release -SkipBuild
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
	# 启用后走滚动升级(不删除现有应用)。要求已递增 manifest 里的 Version。
	[switch]$Upgrade,
	# SDK 辅助模块路径,内含 Publish-New/UpgradedServiceFabricApplication 等函数
	[string]$SdkModule = "$env:ProgramFiles\Microsoft SDKs\Service Fabric\Tools\PSModule\ServiceFabricSDK\ServiceFabricSDK.psm1"
)

$ErrorActionPreference = "Stop"
$repoRoot = $PSScriptRoot

# 关键路径
$sfproj         = Join-Path $repoRoot "ResilienceDrillSimulator\ResilienceDrillSimulator.sfproj"
$pkgPath        = Join-Path $repoRoot "ResilienceDrillSimulator\pkg\$Configuration"
$msbuild        = "C:\Program Files\Microsoft Visual Studio\18\Enterprise\MSBuild\Current\Bin\MSBuild.exe"

function Write-Step($msg) { Write-Host "`n=== $msg ===" -ForegroundColor Cyan }

# --- 1) 打包 ---
if (-not $SkipBuild) {
	Write-Step "步骤 1/4: 打包应用 ($Configuration|$Platform)"
	if (-not (Test-Path $msbuild)) {
		throw "找不到 MSBuild: $msbuild （请按你的 VS 安装路径修改 `$msbuild）"
	}
	& $msbuild $sfproj /t:Package /p:Configuration=$Configuration /p:Platform=$Platform /nologo /verbosity:minimal
	if ($LASTEXITCODE -ne 0) { throw "MSBuild 打包失败 (exit $LASTEXITCODE)" }
} else {
	Write-Step "步骤 1/4: 跳过打包 (-SkipBuild)"
}

if (-not (Test-Path $pkgPath)) { throw "找不到应用包目录: $pkgPath" }

# --- 2) 连接集群 + 加载 SDK 模块 ---
Write-Step "步骤 2/4: 连接本地集群 $ClusterEndpoint"
Import-Module ServiceFabric
Connect-ServiceFabricCluster $ClusterEndpoint | Out-Null
Write-Host "已连接。" -ForegroundColor Green

if (-not (Test-Path $SdkModule)) {
	throw "找不到 SDK 模块: $SdkModule （请按你的 Service Fabric SDK 安装路径修改 -SdkModule）"
}
Import-Module $SdkModule

if ($Upgrade) {
	# ============ 滚动升级模式 ============
	Write-Step "步骤 3/4: 跳过清理(升级模式,保留现有应用)"

	Write-Step "步骤 4/4: 滚动升级应用"
	$existingApp = Get-ServiceFabricApplication -ApplicationName $ApplicationName -ErrorAction SilentlyContinue
	if (-not $existingApp) {
		throw "升级模式要求应用已存在,但集群中未找到 $ApplicationName。请先不带 -Upgrade 做一次初始部署。"
	}

	# 监视式升级:失败自动回滚。要求包内 manifest 的 Version 已高于当前已注册版本。
	$upgradeParams = @{
		FailureAction              = 'Rollback'
		Force                      = $true
		Monitored                  = $true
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
	# ============ 全新部署模式(删旧装新) ============
	Write-Step "步骤 3/4: 清理已存在的旧应用/类型"

	$existingApp = Get-ServiceFabricApplication -ApplicationName $ApplicationName -ErrorAction SilentlyContinue
	if ($existingApp) {
		Write-Host "删除已存在的应用实例 $ApplicationName ..." -ForegroundColor Yellow
		Remove-ServiceFabricApplication -ApplicationName $ApplicationName -Force -ErrorAction Stop
	} else {
		Write-Host "无同名应用实例,跳过。" -ForegroundColor Gray
	}

	$existingType = Get-ServiceFabricApplicationType -ApplicationTypeName $ApplicationTypeName -ErrorAction SilentlyContinue |
		Where-Object { $_.ApplicationTypeVersion -eq $ApplicationTypeVersion }
	if ($existingType) {
		Write-Host "反注册应用类型 $ApplicationTypeName v$ApplicationTypeVersion ..." -ForegroundColor Yellow
		Unregister-ServiceFabricApplicationType -ApplicationTypeName $ApplicationTypeName `
			-ApplicationTypeVersion $ApplicationTypeVersion -Force -ErrorAction Stop
	} else {
		Write-Host "无同版本应用类型,跳过。" -ForegroundColor Gray
	}

	Write-Step "步骤 4/4: 部署应用(全新创建)"
	Publish-NewServiceFabricApplication `
		-ApplicationPackagePath $pkgPath `
		-ApplicationName $ApplicationName `
		-Action RegisterAndCreate `
		-ApplicationParameter @{} `
		-OverwriteBehavior 'SameAppTypeAndVersion'
}

Write-Step "完成"
Get-ServiceFabricApplication -ApplicationName $ApplicationName
Write-Host "`nService Fabric Explorer: http://localhost:19080/Explorer" -ForegroundColor Cyan
Write-Host "FrontendService 健康检查: http://localhost:8081/api/v1/health" -ForegroundColor Cyan
