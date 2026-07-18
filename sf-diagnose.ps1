# Service Fabric 应用部署诊断脚本
# 用于诊断 "Unable to determine whether the application is installed" 错误

Write-Host "=== Service Fabric 应用诊断 ===" -ForegroundColor Cyan

# 检查本地集群连接
Write-Host "`n[步骤 1] 检查集群连接状态..." -ForegroundColor Yellow
try {
	$cluster = Get-ServiceFabricClusterConnection -ErrorAction Stop
	Write-Host "✅ 已连接到集群" -ForegroundColor Green
	Write-Host "   连接端点: $($cluster.ConnectionEndpoint)" -ForegroundColor Green
} catch {
	Write-Host "❌ 未连接到集群" -ForegroundColor Red
	Write-Host "   请运行: Connect-ServiceFabricCluster" -ForegroundColor Yellow
	exit 1
}

# 检查现有应用
Write-Host "`n[步骤 2] 检查现有应用..." -ForegroundColor Yellow
try {
	$apps = Get-ServiceFabricApplication -ErrorAction SilentlyContinue
	if ($apps) {
		Write-Host "已找到应用:" -ForegroundColor Green
		foreach ($app in $apps) {
			Write-Host "  - $($app.ApplicationName) (v$($app.ApplicationTypeVersion))" -ForegroundColor Green
		}
	} else {
		Write-Host "集群中无应用实例" -ForegroundColor Yellow
	}
} catch {
	Write-Host "获取应用失败: $_" -ForegroundColor Red
}

# 检查已注册的应用类型
Write-Host "`n[步骤 3] 检查已注册的应用类型..." -ForegroundColor Yellow
try {
	$appTypes = Get-ServiceFabricApplicationType -ErrorAction SilentlyContinue
	if ($appTypes) {
		Write-Host "已注册的应用类型:" -ForegroundColor Green
		foreach ($type in $appTypes) {
			Write-Host "  - $($type.ApplicationTypeName) (v$($type.ApplicationTypeVersion))" -ForegroundColor Green
		}
	} else {
		Write-Host "⚠️  未找到已注册的应用类型" -ForegroundColor Yellow
		Write-Host "需要: ResilienceDrillSimulatorType" -ForegroundColor Yellow
	}
} catch {
	Write-Host "获取应用类型失败: $_" -ForegroundColor Red
}

# 检查发布日志
Write-Host "`n[步骤 4] 检查发布配置文件..." -ForegroundColor Yellow
$publishProfiles = @(
	"ResilienceDrillSimulator\PublishProfiles\Local.1Node.xml"
	"ResilienceDrillSimulator\PublishProfiles\Cloud.xml"
)

foreach ($profile in $publishProfiles) {
	$fullPath = "C:\Users\huiyanxing\source\repos\ResilienceDrillSimulator\$profile"
	if (Test-Path $fullPath) {
		Write-Host "✅ 找到: $profile" -ForegroundColor Green
	} else {
		Write-Host "❌ 缺失: $profile" -ForegroundColor Red
	}
}

Write-Host "`n=== 诊断完成 ===" -ForegroundColor Cyan
Write-Host "`n建议操作:" -ForegroundColor Yellow
Write-Host "1. 如果应用类型未找到，需要注册应用"
Write-Host "2. 使用 Publish-NewServiceFabricApplication 或 Visual Studio 发布"
Write-Host "3. 检查 Visual Studio 输出窗口中的详细错误信息"
