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

# 滚动升级（不删除现有应用，保留状态；见下方说明）
.\deploy-local.ps1 -Upgrade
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
| `-Upgrade` | 关 | 走滚动升级而非删旧装新 |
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
Service Fabric 升级要求新包的版本**高于**已注册版本。改完代码后，按改动范围递增以下 `Version`：
- 改了某个服务的代码/配置 → 提高该服务 `PackageRoot\ServiceManifest.xml` 里对应
  `CodePackage` / `ConfigPackage` 的 `Version`，以及 `ServiceManifest` 自身的 `Version`；
- 在 `ApplicationPackageRoot\ApplicationManifest.xml` 中，把对应 `ServiceManifestRef` 的
  `ServiceManifestVersion` 同步更新，并提高 `ApplicationTypeVersion`。

然后运行：
```powershell
.\deploy-local.ps1 -Upgrade
```
升级为**监视式**（`Monitored` + `FailureAction=Rollback`）：健康检查不通过会自动回滚。

---

## 验证部署
```powershell
Connect-ServiceFabricCluster localhost:19000
Get-ServiceFabricApplication            # ApplicationStatus 应为 Ready
```
- Service Fabric Explorer：<http://localhost:19080/Explorer>
- FrontendService 健康检查：<http://localhost:8081/api/v1/health>

---

## 常见问题

**`Unable to determine whether the application is installed on the cluster or not`**
发布脚本连不上/查询不了集群。确认：本地集群在运行、以管理员运行、在**同一会话**里已 `Connect-ServiceFabricCluster`。

**`Copy-ServiceFabricApplicationPackage : Service does not exist`**
手写了 `-ImageStoreConnectionString "fabric:ImageStore"`，但本地集群用的是文件型 image store。改用 `deploy-local.ps1`（自动获取正确连接串）。

**`.sfproj` 在 VS 中显示 "Unsupported / 无法加载"**
当前 VS 未安装或不支持 Service Fabric Tools。可在 *Visual Studio Installer* 勾选 **Azure Service Fabric Tools**；若该版本不提供，则用本文档的命令行方式部署。
