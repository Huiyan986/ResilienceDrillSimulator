# 保护ApplicationParameters文件不被清空的PowerShell脚本
# 在Build之后运行此脚本来恢复参数文件

param(
	[string]$ConfigType = "Local.1Node"  # Local.1Node 或 Cloud
)

Write-Host "=== Service Fabric ApplicationParameters 保护脚本 ===" -ForegroundColor Cyan

$projectRoot = Split-Path -Parent $PSScriptRoot
$appParamsDir = "$projectRoot\ResilienceDrillSimulator\ApplicationParameters"
$appPackageDir = "$projectRoot\ResilienceDrillSimulator\ApplicationPackageRoot\ApplicationParameters"

# 确保源文件存在
$sourceFile = "$appParamsDir\$ConfigType.xml"
if (-not (Test-Path $sourceFile)) {
	Write-Host "❌ 错误：源文件不存在: $sourceFile" -ForegroundColor Red
	exit 1
}

# 确保目标目录存在
if (-not (Test-Path $appPackageDir)) {
	New-Item -ItemType Directory -Path $appPackageDir -Force | Out-Null
}

# 复制文件到ApplicationPackageRoot
$targetFile = "$appPackageDir\$ConfigType.xml"
Copy-Item -Path $sourceFile -Destination $targetFile -Force
Write-Host "✅ 已恢复参数文件: $targetFile" -ForegroundColor Green

# 验证文件内容
$content = Get-Content $targetFile
if ($content -match "<Parameter Name") {
	Write-Host "✅ 参数文件内容正确" -ForegroundColor Green
} else {
	Write-Host "⚠️  警告：参数文件可能为空" -ForegroundColor Yellow
}
