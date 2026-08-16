# ResilienceDrillSimulator

一个 Service Fabric 应用，包含三个服务：

| 服务 | 类型 | 说明 |
|------|------|------|
| `FrontendService` | Stateless | ASP.NET Core + HttpSys 前端，监听 **8081**，提供 `/api/v1/health` 等 API |
| `ClusterStoreService` | Stateful | 集群数据存储 |
| `ReportStoreService` | Stateful | 报表数据存储 |

应用类型名：`ResilienceDrillSimulatorType`，应用名：`fabric:/ResilienceDrillSimulator`。

---

## 本地部署（deploy-local.ps1）

由于 `.sfproj`（传统非 SDK 风格的 Service Fabric 应用项目）在部分新版 Visual Studio 中无法加载，仓库提供了 `deploy-local.ps1`，用**命令行**完成打包与部署，绕过 IDE。

### 前置条件
- 已安装 **Service Fabric SDK / Runtime**，并启动本地集群
  （托盘 → *Service Fabric Local Cluster Manager* → *Start Local Cluster*）。
- 本地集群可通过 `localhost:19000` 访问；Explorer：<http://localhost:19080/Explorer>。
- **以管理员身份**打开 `pwsh`（部署到本地集群需要提权）。
- 首次可能需要放开执行策略：`Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`。

### 常用命令

```powershell
# 首次部署 / 改了代码后重新部署（打包 → 删旧 → 全新创建）
.\deploy-local.ps1

# 已打过包，仅重新部署（跳过 MSBuild）
.\deploy-local.ps1 -SkipBuild

# 部署 Release 配置
.\deploy-local.ps1 -Configuration Release

# 5 节点集群：有状态服务用 3 副本
.\deploy-local.ps1 -ReplicaSetSize 3

# 自定义 ReportStoreService 分区数（默认 3）
.\deploy-local.ps1 -ReportPartitionCount 5

# 滚动升级（保留状态，逐 UD 更新）—— 必须给新版本号
.\deploy-local.ps1 -Upgrade -NewVersion 1.0.1
```

### 脚本流程
1. **Package** — 用 MSBuild 对 `.sfproj` 执行 `Package` 目标，输出到 `ResilienceDrillSimulator\pkg\<Configuration>`。
2. **Connect** — 在当前会话连接 `localhost:19000`，并加载 SDK 辅助模块 `ServiceFabricSDK.psm1`。
3. **清理 / 跳过** — 默认模式删除旧应用实例并反注册旧应用类型；`-Upgrade` 模式跳过此步。
4. **Deploy** — 默认调用 `Publish-NewServiceFabricApplication`（全新创建）；`-Upgrade` 调用 `Publish-UpgradedServiceFabricApplication`（监视式滚动升级，失败自动回滚）。

> SDK 函数会**自动从集群清单读取正确的 image store 连接串**，因此不会出现手写 `fabric:ImageStore` 导致的
> `Copy-ServiceFabricApplicationPackage : Service does not exist` 错误。

### 参数
| 参数 | 默认值 | 说明 |
|------|--------|------|
| `-Configuration` | `Debug` | 构建配置（`Debug` / `Release`） |
| `-Platform` | `x64` | 构建平台 |
| `-ApplicationName` | `fabric:/ResilienceDrillSimulator` | 应用实例名 |
| `-ApplicationTypeName` | `ResilienceDrillSimulatorType` | 应用类型名 |
| `-ApplicationTypeVersion` | `1.0.0` | 清理时匹配的类型版本 |
| `-ClusterEndpoint` | `localhost:19000` | 集群连接端点 |
| `-SkipBuild` | 关 | 跳过 MSBuild 打包 |
| `-Upgrade` | 关 | 走滚动升级而非删旧装新（需配合 `-NewVersion`） |
| `-NewVersion` | 无 | 打包前统一抬升 App + 3 个 ServiceManifest 的 Version/Code/Config；`-Upgrade` 必填 |
| `-ReplicaSetSize` | `1` | 有状态服务副本数（单节点用 1，5 节点用 3） |
| `-ReportPartitionCount` | `3` | `ReportStoreService` 的分区数（演示 SF 分区） |
| `-SdkModule` | SDK 默认路径 | `ServiceFabricSDK.psm1` 路径 |

> 如果你的 VS 或 SDK 装在非默认路径，请调整脚本顶部的 `$msbuild` 变量或 `-SdkModule` 参数。

---

## 全新部署 vs. 滚动升级

| | 全新部署（默认） | 滚动升级（`-Upgrade`） |
|---|---|---|
| 现有应用 | 先删除再重建 | 保留，逐节点滚动更新 |
| 有状态服务的数据 | **丢失** | **保留** |
| 是否需要改版本号 | 否 | **是**（见下） |
| 适用场景 | 开发阶段快速迭代 | 模拟生产升级 / 需要保状态 |

### 使用 `-Upgrade` 前必须递增版本号
Service Fabric 升级要求新包的版本**高于**已注册版本。脚本用 `-NewVersion` **自动统一抬升**所有相关版本，无需手改多处：

```powershell
.\deploy-local.ps1 -Upgrade -NewVersion 1.0.1
```

`-NewVersion` 会在打包前用 `Set-ManifestVersions` 正则重写：
- `ApplicationPackageRoot\ApplicationManifest.xml` 的 `ApplicationTypeVersion` 与三个 `ServiceManifestVersion`；
- 每个 `PackageRoot\ServiceManifest.xml` 的 `ServiceManifest` `Version` + `CodePackage` + `ConfigPackage`。

即使代码未变，版本号不同即可触发滚动升级（经典升级演示）。升级为**监视式**（`Monitored` + `FailureAction=Rollback` + 健康检查窗口）：健康检查不通过会自动回滚。忘了给 `-NewVersion` 会直接报错提示。

---

## 验证与观测

### 部署状态
```powershell
Connect-ServiceFabricCluster localhost:19000
Get-ServiceFabricApplication            # ApplicationStatus 应为 Ready
Get-ServiceFabricService -ApplicationName fabric:/ResilienceDrillSimulator
```
- Service Fabric Explorer：<http://localhost:19080/Explorer>
- 部署脚本末尾会自动创建并列出三个服务（`FrontendService` / `ClusterStoreService` / `ReportStoreService`）。

### 应用入口与 API

> **能在浏览器直接打开的只有「GET + 无参数」的地址**（下方"可直接访问"两行）。其余是 API 描述（`方法 + 相对路径`），POST/PUT/DELETE 浏览器地址栏发不了，`{id}`/`{name}` 是需替换的占位符——请用 `curl` / `Invoke-RestMethod` / Postman 调用。

**可直接在浏览器访问（GET）**

| 入口 | 地址 | 说明 |
|------|------|------|
| Web UI（SPA） | <http://localhost:8081/> | 演练页 `/`、集群配置页 `/config`、结果页 `/result/:id` |
| 健康检查 | <http://localhost:8081/api/v1/health> | 原始 JSON（给探针用） |
| 集群拓扑 | <http://localhost:8081/api/v1/cluster> | 当前活动拓扑 |
| 拓扑列表 | <http://localhost:8081/api/v1/cluster/topologies> | 已保存的命名拓扑名列表 |
| 升级进度 | <http://localhost:8081/api/v1/cluster/upgrade-status> | 只读；非集群环境返回 `available=false` |

**需要用 HTTP 客户端调用（非 GET 或带参数）**

| 端点 | 方法 | 说明 |
|------|------|------|
| `/api/v1/simulation/run` | POST | body: `FailureRequest`（`failureType` 为数字枚举 AZ=0/Colo=1/Row=2/Nodes=3） |
| `/api/v1/reports/{id}` | GET | `{id}` 替换为真实报告 id；经分区哈希路由存取 |
| `/api/v1/cluster/topologies/{name}` | GET / DELETE | 取/删某命名拓扑 |
| `/api/v1/cluster/topologies` | POST | body: `ClusterSpec`，保存命名拓扑 |
| `/api/v1/cluster/active/{name}` | PUT | 切换活动拓扑 |

示例（PowerShell）：
```powershell
# 运行一次 AZ1 故障演练，拿回报告
$body = @{ failureType = 0; failure = "AZ1" } | ConvertTo-Json
$r = Invoke-RestMethod http://localhost:8081/api/v1/simulation/run -Method Post -ContentType application/json -Body $body
$r.id, $r.beforeReadinessPercent, $r.afterReadinessPercent

# 按 id 取回报告
Invoke-RestMethod "http://localhost:8081/api/v1/reports/$($r.id)"
```

### 观测滚动升级
升级期间**新旧版本共存、逐 UD 替换**，观测方式分两段：

**升级中**（不依赖被升级的应用本身）：
```powershell
$u = Get-ServiceFabricApplicationUpgrade -ApplicationName fabric:/ResilienceDrillSimulator
"$($u.UpgradeState)  当前UD=$($u.CurrentUpgradeDomainProgress.UpgradeDomainName)  目标=$($u.TargetApplicationTypeVersion)"
```
可看到 `RollingForwardInProgress` 逐步走过 UD0 → UD1 → UD2 → …（每 UD 间有健康检查停顿）；或在 SFX 里观察。

> 注意：升级进行中访问 `GET /api/v1/cluster/upgrade-status` 可能返回 SPA 的 `index.html`——因为**当时运行的 FrontendService 仍是旧版**（尚未升级到含该端点的新版本）。这是滚动升级的正常现象。

**升级后**（FrontendService 已是新版）：
```powershell
Invoke-RestMethod http://localhost:8081/api/v1/cluster/upgrade-status
# available=True state=RollingForwardCompleted target=1.0.1 completedUpgradeDomains=[0,1,2,3,4]
```
或在 Web UI 的 **Configure** 页底部看 Upgrade Status 面板（每 5s 轮询，展示 UD 进度条）。

> 单节点集群只有一个 UD，看不到逐 UD 走查；5 节点集群可完整看到 UD0–4 推进。

### 检查分区
`ReportStoreService` 已分为多分区（默认 3）：
```powershell
Get-ServiceFabricPartition -ServiceName fabric:/ResilienceDrillSimulator/ReportStoreService
```
在 SFX 里展开 `ReportStoreService` 也能看到多个 partition，而 `ClusterStoreService` 只有 1 个。同一 `reportId` 经稳定哈希恒定路由到同一分区（多份报告写入后仍能按 id 全部取回即证明路由正确）。

---

## 常见问题

**`Unable to determine whether the application is installed on the cluster or not`**
发布脚本连不上/查询不了集群。确认：本地集群在运行、以管理员运行、在**同一会话**里已 `Connect-ServiceFabricCluster`。

**`Copy-ServiceFabricApplicationPackage : Service does not exist`**
手写了 `-ImageStoreConnectionString "fabric:ImageStore"`，但本地集群用的是文件型 image store。改用 `deploy-local.ps1`（自动获取正确连接串）。

**`.sfproj` 在 VS 中显示 "Unsupported / 无法加载"**
当前 VS 未安装或不支持 Service Fabric Tools。可在 *Visual Studio Installer* 勾选 **Azure Service Fabric Tools**；若该版本不提供，则用本文档的命令行方式部署。
