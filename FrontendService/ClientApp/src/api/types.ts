// TypeScript mirrors of the ResilienceDrill.Models DTOs.
// NOTE: ASP.NET Core serializes with default System.Text.Json options:
//  - property names are camelCase
//  - enums are serialized as NUMBERS (no JsonStringEnumConverter configured)

/** Failure scope. Values MUST match the C# enum order (integer serialization). */
export enum FailureType {
  AZ = 0,
  Colo = 1,
  Row = 2,
  Nodes = 3,
}

/** Replica role. Serialized as a number by the backend. */
export enum ReplicaRole {
  Primary = 0,
  Secondary = 1,
}

/** Partition health status. Serialized as a number by the backend. */
export enum PartitionHealthStatus {
  Healthy = 0,
  NoPrimary = 1,
  QuorumLost = 2,
  /** Reads still served, writes refused: below MinReplicaSetSize. */
  WriteQuorumAtRisk = 3,
}

export interface Node {
  name: string;
  az: string;
  colo: string;
  row: string;
  /** Service Fabric node type. Empty for synthetic topologies. */
  nodeType: string;
  isLost: boolean;
}

export interface Replica {
  partitionId: string;
  node: Node;
  role: ReplicaRole;
  isPrimary: boolean;
  isLost: boolean;
  /** Service Fabric replica id. Empty for synthetic topologies. */
  replicaId: string;
  /** Raw composite state from the snapshot, e.g. "Ready Up". */
  rawState: string;
  /** Whether the replica was ready before any failure was injected. */
  isBaselineReady: boolean;
}

export interface Partition {
  id: string;
  serviceName: string;
  replicas: Replica[];
  targetReplicaSetSize: number;
  minReplicaSetSize: number;
  /** Authoritative quorum size; 0 for synthetic topologies. */
  quorumSize: number;
  ownerAlias: string;
  serviceTreeServiceName: string;
  /** Whether the partition counts toward drill readiness scoring. */
  participatesInDrill: boolean;
}

export interface Cluster {
  clusterId: string;
  nodes: Node[];
  partitions: Partition[];
}

export interface FailureRequest {
  failureType: FailureType;
  failure?: string | null;
  nodeNames?: string[] | null;
}

export interface AffectedResult {
  affectedNodes: string[];
  affectedReplicas: string[];
}

export interface PartitionHealth {
  partitionId: string;
  serviceName: string;
  status: PartitionHealthStatus;
  totalReplicas: number;
  lostReplicas: number;
  hasPrimary: boolean;
  aliveReplicas: number;
  /** Quorum size actually applied to this assessment. */
  effectiveQuorumSize: number;
  /** 0 when the source supplied none, meaning the write-quorum check was skipped. */
  minReplicaSetSize: number;
}

export interface ReadinessResult {
  healthyPartitions: number;
  noPrimaryPartitions: number;
  quorumLostPartitions: number;
  /** Read-only degraded partitions; not counted as healthy. */
  writeQuorumAtRiskPartitions: number;
  totalPartitions: number;
  readinessPercent: number;
  partitionHealthDetails: PartitionHealth[];
}

export interface ScopeInstanceResult {
  instance: string;
  readinessPercent: number;
  totalPartitions: number;
  impactedPartitions: number;
}

export interface ResilienceScope {
  azResilient: boolean;
  coloResilient: boolean;
  rowResilient: boolean;
  testedAZs?: string[] | null;
  testedColos?: string[] | null;
  testedRows?: string[] | null;
  azResults: ScopeInstanceResult[];
  coloResults: ScopeInstanceResult[];
  rowResults: ScopeInstanceResult[];
}

export interface DrillReport {
  id: string;
  timestamp: string;
  failureScenario: FailureRequest;
  beforeReadinessPercent: number;
  afterReadinessPercent: number;
  afterReadiness: ReadinessResult;
  affectedResources: AffectedResult;
  impactedPartitions: number;
  resilienceAnalysis?: ResilienceScope | null;
  insight?: DrillInsight | null;
}

// --- Drill insight (AI analyst) ---

/** Placement dimension. Numeric to match backend enum serialization. */
export enum FaultDimension {
  AZ = 0,
  Colo = 1,
  Row = 2,
}

export enum RiskLevel {
  Low = 0,
  Medium = 1,
  High = 2,
  Critical = 3,
}

export enum FindingSeverity {
  Info = 0,
  Warning = 1,
  Critical = 2,
}

export interface DomainImpact {
  dimension: FaultDimension;
  value: string;
  nodesInDomain: number;
  replicasInDomain: number;
  primariesInDomain: number;
  partitionsTouched: number;
  partitionsNoPrimary: number;
  partitionsQuorumLost: number;
  partitionsWriteQuorumAtRisk: number;
  readinessAfterPercent: number;
  isSinglePointOfFailure: boolean;
  impactedPartitions: number;
}

export interface PartitionRisk {
  partitionId: string;
  serviceName: string;
  status: PartitionHealthStatus;
  targetReplicaSetSize: number;
  placedReplicas: number;
  aliveReplicas: number;
  quorumSize: number;
  quorumMargin: number;
  hasPrimary: boolean;
  nextWeakestDimension?: FaultDimension | null;
  nextWeakestDomain?: string | null;
  maxSurvivingConcentration: number;
  riskLevel: RiskLevel;
  reason: string;
}

export interface LayoutFinding {
  code: string;
  severity: FindingSeverity;
  title: string;
  detail: string;
  evidence: string[];
  recommendation: string;
}

export interface AnalystAction {
  order: number;
  title: string;
  detail: string;
  relatedFindingCodes: string[];
}

export interface AiAnalysis {
  provider: string;
  model?: string | null;
  isFallback: boolean;
  fallbackReason?: string | null;
  generatedAtUtc: string;
  summary: string;
  rootCause: string;
  recoverySteps: AnalystAction[];
  optimizations: AnalystAction[];
}

export interface DrillInsight {
  reportId: string;
  generatedAtUtc: string;
  clusterId: string;
  totalNodes: number;
  totalPartitions: number;
  domainImpacts: DomainImpact[];
  partitionRisks: PartitionRisk[];
  findings: LayoutFinding[];
  layoutScore: number;
  analysis: AiAnalysis;
}

export interface HealthStatus {
  status: string;
  uptime: string;
  timestamp: string;
}

/** Replica placement strategy. Numeric to match backend enum serialization. */
export enum PlacementStrategy {
  MaxAZSpread = 0,
  PackByColo = 1,
  Random = 2,
  Manual = 3,
}

export interface NodeGroupSpec {
  az: string;
  colo: string;
  row: string;
  count: number;
  namePrefix?: string | null;
}

export interface ManualPlacement {
  partitionId: string;
  nodeNames: string[];
}

export interface AppSpec {
  serviceName: string;
  partitionCount: number;
  targetReplicaSetSize: number;
  strategy?: PlacementStrategy | null;
  manualPlacements: ManualPlacement[];
}

export interface ClusterSpec {
  name: string;
  clusterId?: string | null;
  nodeGroups: NodeGroupSpec[];
  explicitNodes: Node[];
  applications: AppSpec[];
  defaultStrategy: PlacementStrategy;
}

export interface UpgradeStatus {
  available: boolean;
  inProgress: boolean;
  upgradeState?: string | null;
  targetAppTypeVersion?: string | null;
  currentUpgradeDomain?: string | null;
  completedUpgradeDomains: string[];
  pendingUpgradeDomains: string[];
  startTimestampUtc?: string | null;
  failureReason?: string | null;
}

// --- Real cluster import ---

/** A real cluster available for import, as listed by the catalog. */
export interface ClusterSummary {
  clusterName: string;
  fleet: string;
  totalPartitions: number;
  distinctAZs: number;
  distinctColos: number;
  distinctRows: number;
  /** Null means no resilience expectation is configured upstream. */
  expectedAZResilience?: boolean | null;
  expectedColoResilience?: boolean | null;
  expectedRowResilience?: boolean | null;
  azNonResilientPartitions: number;
  coloNonResilientPartitions: number;
  rowNonResilientPartitions: number;
  unavailablePartitions: number;
  inQuorumLossPartitions: number;
  snapshotTime?: string | null;
  latestSourceData?: string | null;
  /** Snapshot is older than the freshness threshold. */
  isStale: boolean;
  /** Whether a partition snapshot can actually be fetched for this cluster. */
  snapshotAvailable: boolean;
}

/** Counters describing what an import produced. */
export interface RealClusterImportStats {
  totalPartitions: number;
  totalNodes: number;
  totalReplicas: number;
  /** Partitions excluded from scoring due to pre-existing production damage. */
  excludedPartitions: number;
  notReadyReplicas: number;
  distinctAZs: number;
  distinctColos: number;
  distinctRows: number;
  snapshotTime?: string | null;
}

export interface RealClusterImportResponse {
  topologyName: string;
  persisted: boolean;
  activated: boolean;
  cluster: Cluster;
  summary?: ClusterSummary | null;
  stats: RealClusterImportStats;
  warnings: string[];
}
