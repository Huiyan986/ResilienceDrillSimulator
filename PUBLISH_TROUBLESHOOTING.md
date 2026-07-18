# Service Fabric 应用发布故障排查 - 完整解决方案

## 错误症状
```
Unable to determine whether the application is installed on the cluster or not
```

## 根本原因分析

这个错误通常由以下原因导致：

1. **版本冲突** - 应用已存在但版本号不一致
2. **发布配置文件缺失** - PublishProfiles 文件夹中没有配置
3. **应用包损坏** - bin/obj 中的临时文件有问题
4. **权限问题** - 缺少集群访问权限
5. **应用类型未注册** - 集群中无此应用类型

## 完整解决步骤

### 方案 A: 完全清理重新发布（推荐）

#### 第1步: 在PowerShell中移除现有应用

```powershell
# 连接到集群
Connect-ServiceFabricCluster

# 列出所有应用
Get-ServiceFabricApplication

# 如果存在 fabric:/ResilienceDrillSimulator，删除它
$appName = "fabric:/ResilienceDrillSimulator"
$existingApp = Get-ServiceFabricApplication -ApplicationName $appName -ErrorAction SilentlyContinue

if ($existingApp) {
	Write-Host "应用存在，删除中..."
	Remove-ServiceFabricApplication -ApplicationName $appName -Force

	# 等待删除完成
	Start-Sleep -Seconds 5

	Write-Host "应用已删除"
}

# 列出应用类型
Get-ServiceFabricApplicationType

# 如果存在类型，也删除它
$typeName = "ResilienceDrillSimulatorType"
$existingType = Get-ServiceFabricApplicationType -ApplicationTypeName $typeName -ErrorAction SilentlyContinue

if ($existingType) {
	Write-Host "应用类型存在，删除中..."
	Unregister-ServiceFabricApplicationType -ApplicationTypeName $typeName -ApplicationTypeVersion "1.0.0" -Force
	Start-Sleep -Seconds 3
	Write-Host "应用类型已删除"
}
```

#### 第2步: 清理VS编译输出

1. Visual Studio 中关闭解决方案
2. 删除这些文件夹中的所有内容：
   ```
   FrontendService\bin\
   FrontendService\obj\
   ClusterStoreService\bin\
   ClusterStoreService\obj\
   ReportStoreService\bin\
   ReportStoreService\obj\
   ResilienceDrillSimulator\bin\
   ResilienceDrillSimulator\obj\
   ```
3. 在 `ResilienceDrillSimulator` 项目中，删除：
   ```
   ResilienceDrillSimulator\ApplicationPackageRoot\*\bin\
   ```

#### 第3步: 重新打开并编译

1. Visual Studio 重新打开解决方案
2. Build → Clean Solution
3. Build → Rebuild Solution
4. 确保编译成功

#### 第4步: 重新发布

1. 右键 `ResilienceDrillSimulator` 应用项目
2. 选择 **Publish...**
3. 确保：
   - Connection Endpoint: localhost:19000
   - Application Parameters: 选择 **Local.1Node**
4. 点击 **Publish**
5. 等待完成

---

### 方案 B: 使用PowerShell直接发布（如果上述方式仍失败）

```powershell
# 1. 连接
Connect-ServiceFabricCluster

# 2. 定义路径
$appPackagePath = "C:\Users\huiyanxing\source\repos\ResilienceDrillSimulator\ResilienceDrillSimulator\bin\Release\ResilienceDrillSimulator"
$imageStorePath = "ResilienceDrillSimulator_v1.0.0_test"

# 3. 复制应用包到镜像存储
Copy-ServiceFabricApplicationPackage `
	-ApplicationPackagePath $appPackagePath `
	-ImageStorePath $imageStorePath `
	-ShowProgress

# 4. 注册应用类型
Register-ServiceFabricApplicationType -ApplicationPathInImageStore $imageStorePath

# 5. 删除临时应用包
Remove-ServiceFabricApplicationPackage -ImageStorePath $imageStorePath

# 6. 创建应用实例
$appName = "fabric:/ResilienceDrillSimulator"
$appTypeName = "ResilienceDrillSimulatorType"
$appTypeVersion = "1.0.0"

New-ServiceFabricApplication `
	-ApplicationName $appName `
	-ApplicationTypeName $appTypeName `
	-ApplicationTypeVersion $appTypeVersion

Write-Host "应用已创建: $appName"
```

---

### 方案 C: 检查并修复PublishProfiles

确保 `ResilienceDrillSimulator` 项目中存在以下文件夹和文件：

```
ResilienceDrillSimulator\
├── PublishProfiles\
│   ├── Local.1Node.xml         ← 必须存在
│   └── Cloud.xml               ← 可选
├── ApplicationPackageRoot\
│   ├── ApplicationManifest.xml
│   ├── FrontendServicePkg\
│   ├── ClusterStoreServicePkg\
│   └── ReportStoreServicePkg\
```

#### Local.1Node.xml 内容：

```xml
<?xml version="1.0" encoding="utf-8"?>
<PublishProfile xmlns="http://schemas.microsoft.com/2015/06/fabric">
  <ClusterConnectionParameters ConnectionEndpoint="localhost:19000" />
  <ApplicationParameterFile Path="..\ApplicationParameters\Local.1Node.xml" />
  <UpgradeDeploymentMode Mode="Monitored" Enabled="false" />
  <CopyPackageParameters CompressPackage="true" />
</PublishProfile>
```

---

## 验证步骤

### 验证1: 应用已部署

```powershell
Connect-ServiceFabricCluster
Get-ServiceFabricApplication | Where-Object { $_.ApplicationName -eq "fabric:/ResilienceDrillSimulator" }
```

**预期输出：**
```
ApplicationName        : fabric:/ResilienceDrillSimulator
ApplicationTypeName    : ResilienceDrillSimulatorType
ApplicationTypeVersion : 1.0.0
ApplicationStatus      : Ready
```

### 验证2: 在Service Fabric Explorer中查看

访问 http://localhost:19080/Explorer

应该看到：
- Applications → fabric:/ResilienceDrillSimulator
- 其下有三个服务：FrontendService、ClusterStoreService、ReportStoreService

### 验证3: 测试HTTP端点

```powershell
Invoke-RestMethod -Uri "http://localhost:8081/api/v1/health" -Method Get | ConvertTo-Json
```

应该返回 200 OK 和健康状态信息。

---

## 快速参考命令

```powershell
# 连接到本地集群
Connect-ServiceFabricCluster

# 获取所有应用
Get-ServiceFabricApplication

# 删除应用
Remove-ServiceFabricApplication -ApplicationName fabric:/ResilienceDrillSimulator -Force

# 删除应用类型
Unregister-ServiceFabricApplicationType -ApplicationTypeName ResilienceDrillSimulatorType -ApplicationTypeVersion 1.0.0 -Force

# 获取服务
Get-ServiceFabricService -ApplicationName fabric:/ResilienceDrillSimulator

# 获取服务分区
Get-ServiceFabricServicePartition -ServiceName fabric:/ResilienceDrillSimulator/FrontendService

# 获取应用日志
Get-ServiceFabricApplicationHealth -ApplicationName fabric:/ResilienceDrillSimulator | Format-List
```

---

## 如果仍然失败

1. **检查Service Fabric Local Cluster Manager**
   - 确保集群正在运行
   - 检查是否有警告或错误

2. **检查Visual Studio输出窗口**
   - 寻找详细的错误信息
   - 可能是特定的ConfigPackage或CodePackage问题

3. **查看Service Fabric日志**
   ```
   C:\ProgramData\SF\Traces\Traces.etl
   ```

4. **重启集群**
   ```powershell
   # 在Service Fabric Local Cluster Manager中点击"Restart Local Cluster"
   # 或从PowerShell运行
   Stop-ServiceFabricLocalClusterNode
   Start-ServiceFabricLocalClusterNode
   ```

---

## 成功标志

✅ Visual Studio 输出显示: "Ready to use application"
✅ Service Fabric Explorer 显示应用为 Running
✅ GET http://localhost:8081/api/v1/health 返回 200 OK
