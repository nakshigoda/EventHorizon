import type {
  AddInvestigationNoteRequest,
  AlertDetailDto,
  AlertInvestigationDto,
  AlertInvestigationNoteDto,
  AlertQueryParams,
  AlertSummaryDto,
  AuthUserDto,
  CreateDetectionRuleRequest,
  CreateUserRequest,
  DashboardActivityDto,
  DashboardOverviewDto,
  DetectionRuleDto,
  EventDetailDto,
  EventQueryParams,
  EventSummaryDto,
  IngestEventRequest,
  IngestEventResponse,
  LoginRequest,
  PagedResult,
  ProcessingHealthDto,
  RunScenarioRequest,
  ScenarioDefinitionDto,
  ScenarioRunResponse,
  ScenarioRunStatusDto,
  SystemConfigDto,
  SystemStatusDto,
  UpdateAlertStatusRequest,
  UpdateDetectionRuleRequest,
  UpdateSystemConfigRequest,
  UpdateUserRequest,
  UserSummaryDto,
} from "@/types/api";

const API_BASE = import.meta.env.VITE_API_BASE_URL ?? "";

export class ApiError extends Error {
  status: number;
  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

let unauthorizedListener: (() => void) | null = null;

export function setUnauthorizedListener(listener: (() => void) | null) {
  unauthorizedListener = listener;
}

function extractProblemMessage(rawBody: string, status: number): string {
  if (status === 401) {
    return "Authentication required or session expired.";
  }
  if (status === 403 && !rawBody) {
    return "Your role does not have permission for this action.";
  }
  if (!rawBody) return `Request failed with status ${status}`;
  try {
    const parsed = JSON.parse(rawBody) as {
      detail?: string;
      title?: string;
      errors?: Record<string, string[]>;
    };
    if (parsed.errors) {
      const firstError = Object.values(parsed.errors).flat()[0];
      if (firstError) return firstError;
    }
    if (parsed.detail) return parsed.detail;
    if (parsed.title) return parsed.title;
  } catch {
    // Plain response text
  }
  return rawBody;
}

function readCookie(name: string): string | null {
  if (typeof document === "undefined") return null;
  const prefix = `${name}=`;
  for (const part of document.cookie.split(";")) {
    const trimmed = part.trim();
    if (trimmed.startsWith(prefix)) {
      return decodeURIComponent(trimmed.slice(prefix.length));
    }
  }
  return null;
}

async function ensureCsrfToken(): Promise<string | null> {
  const existing = readCookie("XSRF-TOKEN");
  if (existing) return existing;
  try {
    await fetch(`${API_BASE}/api/auth/csrf`, {
      method: "GET",
      credentials: "include",
    });
  } catch {
    return null;
  }
  return readCookie("XSRF-TOKEN");
}

async function request<T>(
  path: string,
  init?: RequestInit,
  options?: { suppressUnauthorizedCallback?: boolean }
): Promise<T> {
  const method = (init?.method ?? "GET").toUpperCase();
  const isUnsafe =
    method === "POST" ||
    method === "PUT" ||
    method === "PATCH" ||
    method === "DELETE";

  const csrfHeaders: Record<string, string> = {};
  if (isUnsafe && path !== "/api/auth/login") {
    const csrfToken = await ensureCsrfToken();
    if (csrfToken) {
      csrfHeaders["X-XSRF-TOKEN"] = csrfToken;
    }
  }

  const response = await fetch(`${API_BASE}${path}`, {
    credentials: "include",
    headers: {
      "Content-Type": "application/json",
      ...csrfHeaders,
      ...(init?.headers ?? {}),
    },
    ...init,
  });

  if (!response.ok) {
    if (response.status === 401 && !options?.suppressUnauthorizedCallback) {
      unauthorizedListener?.();
    }
    const text = await response.text().catch(() => "");
    throw new ApiError(response.status, extractProblemMessage(text, response.status));
  }

  if (response.status === 204 || response.headers.get("content-length") === "0") {
    return undefined as T;
  }

  const text = await response.text();
  if (!text) return undefined as T;
  return JSON.parse(text) as T;
}

function buildQuery(params: Record<string, string | number | undefined>): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== "") {
      search.set(key, String(value));
    }
  }
  const qs = search.toString();
  return qs ? `?${qs}` : "";
}

export const apiClient = {
  // Auth
  login: (payload: LoginRequest) =>
    request<AuthUserDto>(
      "/api/auth/login",
      {
        method: "POST",
        body: JSON.stringify(payload),
      },
      { suppressUnauthorizedCallback: true }
    ),

  logout: () =>
    request<void>(
      "/api/auth/logout",
      { method: "POST" },
      { suppressUnauthorizedCallback: true }
    ),

  getMe: () =>
    request<AuthUserDto>("/api/auth/me", undefined, {
      suppressUnauthorizedCallback: true,
    }),

  // Dashboard
  getSystemStatus: () => request<SystemStatusDto>("/api/dashboard/status"),
  getDashboardOverview: () => request<DashboardOverviewDto>("/api/dashboard/overview"),
  getProcessingHealth: () => request<ProcessingHealthDto>("/api/dashboard/processing-health"),
  getDashboardActivity: () => request<DashboardActivityDto>("/api/dashboard/activity"),

  // Events
  listEvents: (params: EventQueryParams = {}) =>
    request<PagedResult<EventSummaryDto>>(
      `/api/events${buildQuery({
        status: params.status,
        severity: params.severity,
        eventType: params.eventType?.trim() || undefined,
        source: params.source?.trim() || undefined,
        page: params.page ?? 1,
        pageSize: params.pageSize ?? 25,
      })}`
    ),

  getEventById: (id: string) => request<EventDetailDto>(`/api/events/${id}`),

  ingestEvent: (payload: IngestEventRequest) =>
    request<IngestEventResponse>("/api/events", {
      method: "POST",
      body: JSON.stringify(payload),
    }),

  retryEvent: (id: string) =>
    request<void>(`/api/events/${id}/retry`, {
      method: "POST",
    }),

  // Alerts & Investigation
  listAlerts: (params: AlertQueryParams = {}) =>
    request<PagedResult<AlertSummaryDto>>(
      `/api/alerts${buildQuery({
        status: params.status,
        severity: params.severity,
        page: params.page ?? 1,
        pageSize: params.pageSize ?? 25,
      })}`
    ),

  getAlertById: (id: string) => request<AlertDetailDto>(`/api/alerts/${id}`),

  getAlertInvestigation: (id: string) =>
    request<AlertInvestigationDto>(`/api/alerts/${id}/investigation`),

  updateAlertStatus: (id: string, payload: UpdateAlertStatusRequest) =>
    request<AlertDetailDto>(`/api/alerts/${id}/status`, {
      method: "PATCH",
      body: JSON.stringify(payload),
    }),

  addAlertNote: (id: string, payload: AddInvestigationNoteRequest) =>
    request<AlertInvestigationNoteDto>(`/api/alerts/${id}/notes`, {
      method: "POST",
      body: JSON.stringify(payload),
    }),

  // Rules
  listRules: () => request<DetectionRuleDto[]>("/api/rules"),
  getRuleById: (id: string) => request<DetectionRuleDto>(`/api/rules/${id}`),
  createRule: (payload: CreateDetectionRuleRequest) =>
    request<DetectionRuleDto>("/api/rules", {
      method: "POST",
      body: JSON.stringify(payload),
    }),
  updateRule: (id: string, payload: UpdateDetectionRuleRequest) =>
    request<DetectionRuleDto>(`/api/rules/${id}`, {
      method: "PATCH",
      body: JSON.stringify(payload),
    }),

  // Scenarios
  listScenarios: () => request<ScenarioDefinitionDto[]>("/api/scenarios"),
  runScenario: (key: string, payload?: RunScenarioRequest) =>
    request<ScenarioRunResponse>(`/api/scenarios/${encodeURIComponent(key)}/run`, {
      method: "POST",
      body: JSON.stringify(payload ?? {}),
    }),
  getScenarioRunStatus: (correlationId: string) =>
    request<ScenarioRunStatusDto>(
      `/api/scenarios/runs/${encodeURIComponent(correlationId)}`
    ),

  // Admin: Users & System Config
  listUsers: () => request<UserSummaryDto[]>("/api/users"),
  createUser: (payload: CreateUserRequest) =>
    request<UserSummaryDto>("/api/users", {
      method: "POST",
      body: JSON.stringify(payload),
    }),
  updateUser: (id: string, payload: UpdateUserRequest) =>
    request<UserSummaryDto>(`/api/users/${id}`, {
      method: "PATCH",
      body: JSON.stringify(payload),
    }),
  getSystemConfig: () => request<SystemConfigDto>("/api/system/config"),
  updateSystemConfig: (payload: UpdateSystemConfigRequest) =>
    request<SystemConfigDto>("/api/system/config", {
      method: "PUT",
      body: JSON.stringify(payload),
    }),
};
