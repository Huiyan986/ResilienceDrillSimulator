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
}

export interface Node {
  name: string;
  az: string;
  colo: string;
  row: string;
  isLost: boolean;
}

export interface Replica {
  partitionId: string;
  node: Node;
  role: ReplicaRole;
  isPrimary: boolean;
  isLost: boolean;
}

export interface Partition {
  id: string;
  serviceName: string;
  replicas: Replica[];
  targetReplicaSetSize: number;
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
}

export interface ReadinessResult {
  healthyPartitions: number;
  noPrimaryPartitions: number;
  quorumLostPartitions: number;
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
