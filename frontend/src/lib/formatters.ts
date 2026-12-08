import type {
  AlertSeverity,
  AlertStatus,
  AttemptOutcome,
  EventSeverity,
  ProcessingStatus,
} from "@/types/api";

export type StatusTone = "neutral" | "muted" | "amber" | "rose" | "lavender";

export function formatDatabaseLabel(provider?: string | null): string {
  if (!provider) return "Database";
  const lower = provider.toLowerCase();
  if (lower.includes("sqlite")) return "SQLite";
  if (lower.includes("sqlserver")) return "SQL Server";
  return provider;
}

export function formatShortId(id: string): string {
  return id.slice(0, 8);
}

export function formatTimestamp(iso?: string | null): string {
  if (!iso) return "—";
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return "—";
  return date.toLocaleString(undefined, {
    month: "short",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
  });
}

export function formatRelativeTime(iso?: string | null): string {
  if (!iso) return "—";
  const ms = Date.now() - new Date(iso).getTime();
  if (Number.isNaN(ms)) return "—";
  const sec = Math.round(ms / 1000);
  if (Math.abs(sec) < 60) return `${sec}s ago`;
  const min = Math.round(sec / 60);
  if (Math.abs(min) < 60) return `${min}m ago`;
  const hrs = Math.round(min / 60);
  if (Math.abs(hrs) < 24) return `${hrs}h ago`;
  return formatTimestamp(iso);
}

export function formatDurationMs(ms?: number | null): string {
  if (ms === null || ms === undefined) return "—";
  if (ms < 1000) return `${ms.toFixed(ms % 1 === 0 ? 0 : 1)} ms`;
  return `${(ms / 1000).toFixed(2)} s`;
}

export function formatJsonPretty(raw: string): string {
  try {
    return JSON.stringify(JSON.parse(raw), null, 2);
  } catch {
    return raw;
  }
}

export function getEventSeverityTone(severity: EventSeverity): StatusTone {
  switch (severity) {
    case "Critical":
    case "High":
      return "rose";
    case "Medium":
      return "amber";
    case "Low":
      return "lavender";
    default:
      return "muted";
  }
}

export function getProcessingStatusTone(status: ProcessingStatus): StatusTone {
  switch (status) {
    case "Failed":
    case "DeadLettered":
      return "rose";
    case "Pending":
    case "Processing":
      return "amber";
    case "Processed":
      return "neutral";
  }
}

export function getAlertSeverityTone(severity: AlertSeverity): StatusTone {
  switch (severity) {
    case "Critical":
    case "High":
      return "rose";
    case "Medium":
      return "amber";
    default:
      return "lavender";
  }
}

export function getAlertStatusTone(status: AlertStatus): StatusTone {
  switch (status) {
    case "Open":
      return "rose";
    case "Acknowledged":
    case "Investigating":
      return "amber";
    case "Resolved":
      return "neutral";
    case "Dismissed":
      return "muted";
  }
}

export function getAttemptOutcomeTone(outcome: AttemptOutcome): StatusTone {
  switch (outcome) {
    case "Succeeded":
      return "neutral";
    case "RetryScheduled":
      return "amber";
    case "Failed":
      return "rose";
  }
}
