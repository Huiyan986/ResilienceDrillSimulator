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

export interface ResilienceScope {
  azResilient: boolean;
  coloResilient: boolean;
  rowResilient: boolean;
  testedAZs?: string[] | null;
  testedColos?: string[] | null;
  testedRows?: string[] | null;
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
}

export interface HealthStatus {
  status: string;
  uptime: string;
  timestamp: string;
}
