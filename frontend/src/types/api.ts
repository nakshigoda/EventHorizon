export type EventSeverity = "Info" | "Low" | "Medium" | "High" | "Critical";
export type ProcessingStatus = "Pending" | "Processing" | "Processed" | "Failed" | "DeadLettered";
export type AttemptOutcome = "Succeeded" | "Failed" | "RetryScheduled";
export type AlertSeverity = "Low" | "Medium" | "High" | "Critical";
export type AlertStatus = "Open" | "Acknowledged" | "Investigating" | "Resolved" | "Dismissed";
export type RuleConditionType = "Threshold" | "SeverityMatch" | "FieldPattern";
export type UserRole = "Viewer" | "SecurityAnalyst" | "Admin";

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface LoginRequest {
  username: string;
  password: string;
}

export interface AuthUserDto {
  id: string;
  username: string;
  displayName: string;
  role: UserRole;
}

export interface UserSummaryDto {
  id: string;
  username: string;
  displayName: string;
  role: UserRole;
  isActive: boolean;
  createdAt: string;
  lastLoginAt: string | null;
}

export interface CreateUserRequest {
  username: string;
  displayName: string;
  password: string;
  role: UserRole;
}

export interface UpdateUserRequest {
  displayName?: string | null;
  role?: UserRole | null;
  isActive?: boolean | null;
}

export interface DashboardOverviewDto {
  totalEvents: number;
  pendingEvents: number;
  processingEvents: number;
  processedEvents: number;
  failedEvents: number;
  deadLetteredEvents: number;
  openAlerts: number;
  criticalAlerts: number;
  enabledRules: number;
  generatedAt: string;
}

export interface ProcessingHealthDto {
  pendingCount: number;
  processingCount: number;
  processedCount: number;
  failedCount: number;
  deadLetteredCount: number;
  totalAttempts: number;
  failedAttempts: number;
  averageDurationMs: number | null;
  lastProcessedAt: string | null;
}

export interface SystemStatusDto {
  service: string;
  status: string;
  databaseConnected: boolean;
  databaseProvider: string;
  timestampUtc: string;
}

export interface AlertLifecycleBreakdownDto {
  open: number;
  acknowledged: number;
  investigating: number;
  resolved: number;
  dismissed: number;
}

export interface AlertSeverityBreakdownDto {
  low: number;
  medium: number;
  high: number;
  critical: number;
}

export interface RecentAttemptDto {
  id: string;
  eventId: string;
  eventType: string;
  attemptNumber: number;
  outcome: AttemptOutcome;
  durationMs: number | null;
  workerInstance: string;
  startedAt: string;
  errorMessage: string | null;
}

export interface RecentInvestigationActivityDto {
  id: string;
  alertId: string;
  alertTitle: string;
  action: string;
  fromStatus: AlertStatus | null;
  toStatus: AlertStatus | null;
  actorUsername: string;
  details: string | null;
  createdAt: string;
}

export interface DashboardActivityDto {
  alertLifecycle: AlertLifecycleBreakdownDto;
  activeAlertSeverity: AlertSeverityBreakdownDto;
  recentAttempts: RecentAttemptDto[];
  recentInvestigations: RecentInvestigationActivityDto[];
}

export interface IngestEventRequest {
  eventType: string;
  source: string;
  severity: EventSeverity;
  actor?: string | null;
  target?: string | null;
  ipAddress?: string | null;
  correlationId?: string | null;
  payloadJson?: string | null;
  occurredAt?: string | null;
}

export interface IngestEventResponse {
  id: string;
  processingStatus: ProcessingStatus;
  receivedAt: string;
}

export interface ProcessingAttemptDto {
  id: string;
  attemptNumber: number;
  outcome: AttemptOutcome;
  startedAt: string;
  completedAt: string | null;
  durationMs: number | null;
  errorMessage: string | null;
  workerInstance: string;
}

export interface EventSummaryDto {
  id: string;
  eventType: string;
  source: string;
  severity: EventSeverity;
  actor: string | null;
  target: string | null;
  ipAddress: string | null;
  processingStatus: ProcessingStatus;
  retryCount: number;
  maxRetries: number;
  occurredAt: string;
  receivedAt: string;
  processedAt: string | null;
  lastError: string | null;
}

export interface EventDetailDto {
  id: string;
  eventType: string;
  source: string;
  severity: EventSeverity;
  actor: string | null;
  target: string | null;
  ipAddress: string | null;
  correlationId: string | null;
  payloadJson: string;
  processingStatus: ProcessingStatus;
  retryCount: number;
  maxRetries: number;
  nextRetryAt: string | null;
  occurredAt: string;
  receivedAt: string;
  processedAt: string | null;
  lastError: string | null;
  attempts: ProcessingAttemptDto[];
}

export interface AlertSummaryDto {
  id: string;
  title: string;
  description: string;
  severity: AlertSeverity;
  status: AlertStatus;
  ruleId: string;
  ruleName: string;
  triggeringEventId: string | null;
  correlatedEventCount: number;
  occurredAt: string;
  createdAt: string;
  acknowledgedAt: string | null;
  resolvedAt: string | null;
}

export interface AlertDetailDto {
  id: string;
  title: string;
  description: string;
  severity: AlertSeverity;
  status: AlertStatus;
  fingerprint: string | null;
  ruleId: string;
  ruleName: string;
  triggeringEventId: string | null;
  occurredAt: string;
  createdAt: string;
  acknowledgedAt: string | null;
  resolvedAt: string | null;
  resolutionNotes: string | null;
  correlatedEventIds: string[];
}

export interface AlertInvestigationNoteDto {
  id: string;
  alertId: string;
  authorUserId: string | null;
  authorUsername: string;
  content: string;
  createdAt: string;
}

export interface AlertHistoryEntryDto {
  id: string;
  alertId: string;
  action: string;
  fromStatus: AlertStatus | null;
  toStatus: AlertStatus | null;
  actorUsername: string;
  details: string | null;
  createdAt: string;
}

export interface AddInvestigationNoteRequest {
  content: string;
}

export interface AlertInvestigationDto {
  alert: AlertDetailDto;
  rule: DetectionRuleDto;
  correlatedEvents: EventDetailDto[];
  notes: AlertInvestigationNoteDto[];
  history: AlertHistoryEntryDto[];
  recommendedAction: string;
}

export interface UpdateAlertStatusRequest {
  status: AlertStatus;
  resolutionNotes?: string | null;
}

export interface DetectionRuleDto {
  id: string;
  name: string;
  description: string;
  conditionType: RuleConditionType;
  eventTypePattern: string;
  sourcePattern: string | null;
  minimumSeverity: EventSeverity | null;
  groupByField: string | null;
  thresholdCount: number;
  windowSeconds: number;
  matchField: string | null;
  matchPattern: string | null;
  resultingSeverity: AlertSeverity;
  cooldownSeconds: number;
  isEnabled: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface CreateDetectionRuleRequest {
  name: string;
  description: string;
  conditionType: RuleConditionType;
  eventTypePattern: string;
  sourcePattern?: string | null;
  minimumSeverity?: EventSeverity | null;
  groupByField?: string | null;
  thresholdCount: number;
  windowSeconds: number;
  matchField?: string | null;
  matchPattern?: string | null;
  resultingSeverity: AlertSeverity;
  cooldownSeconds: number;
  isEnabled: boolean;
}

export interface UpdateDetectionRuleRequest {
  name?: string | null;
  description?: string | null;
  isEnabled?: boolean | null;
  resultingSeverity?: AlertSeverity | null;
  thresholdCount?: number | null;
  windowSeconds?: number | null;
  cooldownSeconds?: number | null;
}

export interface ScenarioDefinitionDto {
  key: string;
  name: string;
  category: string;
  description: string;
  expectedRuleName: string;
  expectedSeverity: AlertSeverity;
  eventCount: number;
  defaultActor: string;
  defaultTarget: string;
}

export interface RunScenarioRequest {
  actor?: string | null;
  target?: string | null;
  ipAddress?: string | null;
}

export interface ScenarioRunResponse {
  scenarioKey: string;
  scenarioName: string;
  correlationId: string;
  generatedEventCount: number;
  eventIds: string[];
  submittedAt: string;
}

export interface ScenarioRunStatusDto {
  correlationId: string;
  totalEvents: number;
  pendingEvents: number;
  processingEvents: number;
  processedEvents: number;
  failedEvents: number;
  deadLetteredEvents: number;
  isCompleted: boolean;
  events: EventSummaryDto[];
  alerts: AlertSummaryDto[];
}

export interface SystemConfigDto {
  pollIntervalSeconds: number;
  batchSize: number;
  defaultMaxRetries: number;
  retryBackoffBaseSeconds: number;
  leaseDurationSeconds: number;
  updatedAt: string;
  updatedBy: string;
}

export interface UpdateSystemConfigRequest {
  pollIntervalSeconds: number;
  batchSize: number;
  defaultMaxRetries: number;
  retryBackoffBaseSeconds: number;
  leaseDurationSeconds: number;
}

export interface EventQueryParams {
  status?: ProcessingStatus;
  severity?: EventSeverity;
  eventType?: string;
  source?: string;
  page?: number;
  pageSize?: number;
}

export interface AlertQueryParams {
  status?: AlertStatus;
  severity?: AlertSeverity;
  page?: number;
  pageSize?: number;
}
