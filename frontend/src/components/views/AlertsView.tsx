import { useCallback, useEffect, useState } from "react";
import { ChevronLeft, ChevronRight, Loader2 } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Select } from "@/components/ui/form-controls";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { apiClient } from "@/lib/api";
import {
  formatTimestamp,
  getAlertSeverityTone,
  getAlertStatusTone,
} from "@/lib/formatters";
import type {
  AlertDetailDto,
  AlertSeverity,
  AlertStatus,
  AlertSummaryDto,
  PagedResult,
  UserRole,
} from "@/types/api";

interface AlertsViewProps {
  userRole: UserRole;
  refreshToken: number;
  onInspectAlert: (alertId: string) => void;
  onAlertUpdated: (alert: AlertDetailDto) => void;
  onErrorNotice: (message: string) => void;
}

const ALERT_STATUSES: AlertStatus[] = [
  "Open",
  "Acknowledged",
  "Investigating",
  "Resolved",
  "Dismissed",
];
const ALERT_SEVERITIES: AlertSeverity[] = ["Low", "Medium", "High", "Critical"];

export function AlertsView({
  userRole,
  refreshToken,
  onInspectAlert,
  onAlertUpdated,
  onErrorNotice,
}: AlertsViewProps) {
  const canOperate = userRole === "Admin" || userRole === "SecurityAnalyst";
  const [statusFilter, setStatusFilter] = useState<AlertStatus | "">("");
  const [severityFilter, setSeverityFilter] = useState<AlertSeverity | "">("");
  const [page, setPage] = useState(1);

  const [data, setData] = useState<PagedResult<AlertSummaryDto> | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [updatingId, setUpdatingId] = useState<string | null>(null);

  const fetchAlerts = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const result = await apiClient.listAlerts({
        status: statusFilter || undefined,
        severity: severityFilter || undefined,
        page,
        pageSize: 20,
      });
      setData(result);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load security alerts.");
    } finally {
      setLoading(false);
    }
  }, [statusFilter, severityFilter, page]);

  useEffect(() => {
    void fetchAlerts();
  }, [fetchAlerts, refreshToken]);

  const handleQuickStatus = async (alertId: string, targetStatus: AlertStatus) => {
    setUpdatingId(alertId);
    try {
      const updated = await apiClient.updateAlertStatus(alertId, { status: targetStatus });
      onAlertUpdated(updated);
      await fetchAlerts();
    } catch (err) {
      onErrorNotice(err instanceof Error ? err.message : "Failed to update alert status.");
    } finally {
      setUpdatingId(null);
    }
  };

  const hasFilters = Boolean(statusFilter || severityFilter);
  const items = data?.items ?? [];

  return (
    <div className="eh-fade-in space-y-6">
      <div className="border-y border-[#2D2132] bg-[#18131E] px-4 py-3.5 flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-3">
          <div className="w-44">
            <Select
              aria-label="Filter alerts by status"
              value={statusFilter}
              onChange={(e) => {
                setStatusFilter(e.target.value as AlertStatus | "");
                setPage(1);
              }}
            >
              <option value="">Status: All</option>
              {ALERT_STATUSES.map((s) => (
                <option key={s} value={s}>
                  {s}
                </option>
              ))}
            </Select>
          </div>
          <div className="w-44">
            <Select
              aria-label="Filter alerts by severity"
              value={severityFilter}
              onChange={(e) => {
                setSeverityFilter(e.target.value as AlertSeverity | "");
                setPage(1);
              }}
            >
              <option value="">Severity: All</option>
              {ALERT_SEVERITIES.map((s) => (
                <option key={s} value={s}>
                  {s}
                </option>
              ))}
            </Select>
          </div>
          {hasFilters && (
            <Button
              variant="ghost"
              size="sm"
              onClick={() => {
                setStatusFilter("");
                setSeverityFilter("");
                setPage(1);
              }}
            >
              Clear
            </Button>
          )}
        </div>

        <span className="font-mono text-[11px] uppercase tracking-[0.08em] text-[#A88EAF]">
          {data ? `${data.totalCount.toLocaleString()} incident(s)` : "—"}
        </span>
      </div>

      {error ? (
        <div className="border-l-2 border-[#C47C82] bg-[#1B1521] p-5 text-xs text-[#C47C82]">
          {error}
        </div>
      ) : loading && !data ? (
        <div className="border-y border-[#2D2132] py-16 flex items-center justify-center gap-2.5 text-xs text-[#A88EAF]">
          <Loader2 className="h-4 w-4 animate-spin" />
          Loading incident triage ledger...
        </div>
      ) : items.length === 0 ? (
        <div className="border-y border-dashed border-[#332437] py-16 text-center space-y-2">
          <div className="font-serif text-2xl text-[#D8C8DC]">
            {hasFilters ? "No alerts match selected filters" : "No security alerts raised"}
          </div>
          <p className="text-xs text-[#A88EAF] max-w-md mx-auto leading-relaxed">
            Alerts generated by enabled detection rules will appear here for acknowledgement,
            investigation, and closure.
          </p>
        </div>
      ) : (
        <div className="border-y border-[#2D2132]">
          <Table>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>Incident</TableHead>
                <TableHead>Rule</TableHead>
                <TableHead>Severity</TableHead>
                <TableHead>Status</TableHead>
                <TableHead>Events</TableHead>
                <TableHead>Occurred</TableHead>
                <TableHead className="text-right">Triage</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {items.map((alert) => {
                const isBusy = updatingId === alert.id;
                const canAcknowledge = alert.status === "Open" || alert.status === "Investigating";
                const canResolve =
                  alert.status === "Open" ||
                  alert.status === "Acknowledged" ||
                  alert.status === "Investigating";

                const severityStrip =
                  alert.severity === "Critical" || alert.severity === "High"
                    ? "border-l-2 border-l-[#C47C82]"
                    : alert.severity === "Medium"
                      ? "border-l-2 border-l-[#D6A66F]"
                      : "border-l-2 border-l-[#A88EAF]/50";

                return (
                  <TableRow
                    key={alert.id}
                    className={`cursor-pointer ${severityStrip}`}
                    onClick={() => onInspectAlert(alert.id)}
                  >
                    <TableCell className="max-w-sm">
                      <div className="font-medium text-[#E9E1E8] truncate">{alert.title}</div>
                      <div className="text-[11px] text-[#A88EAF] truncate mt-0.5">
                        {alert.description}
                      </div>
                    </TableCell>
                    <TableCell className="text-xs text-[#A88EAF]">{alert.ruleName}</TableCell>
                    <TableCell>
                      <Badge appearance="inline" variant={getAlertSeverityTone(alert.severity)}>
                        {alert.severity}
                      </Badge>
                    </TableCell>
                    <TableCell>
                      <Badge appearance="inline" variant={getAlertStatusTone(alert.status)} dot>
                        {alert.status}
                      </Badge>
                    </TableCell>
                    <TableCell className="font-mono text-xs tabular-nums text-[#D8C8DC]">
                      {alert.correlatedEventCount}
                    </TableCell>
                    <TableCell className="font-mono text-[11px] text-[#A88EAF]">
                      {formatTimestamp(alert.occurredAt)}
                    </TableCell>
                    <TableCell
                      className="text-right"
                      onClick={(e) => e.stopPropagation()}
                    >
                      <div className="inline-flex items-center gap-1.5">
                        {canOperate && canAcknowledge && (
                          <Button
                            variant="amber"
                            size="xs"
                            disabled={isBusy}
                            onClick={() => void handleQuickStatus(alert.id, "Acknowledged")}
                          >
                            Acknowledge
                          </Button>
                        )}
                        {canOperate && canResolve && (
                          <Button
                            variant="secondary"
                            size="xs"
                            disabled={isBusy}
                            onClick={() => void handleQuickStatus(alert.id, "Resolved")}
                          >
                            Resolve
                          </Button>
                        )}
                        <Button
                          variant="ghost"
                          size="xs"
                          onClick={() => onInspectAlert(alert.id)}
                        >
                          Investigate
                        </Button>
                      </div>
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>

          {data && (
            <div className="flex flex-wrap items-center justify-between gap-3 border-t border-[#2D2132] bg-[#17121B]/70 px-4 py-3 text-xs text-[#A88EAF]">
              <span className="font-mono text-[11px]">
                Page {data.page} of {Math.max(1, data.totalPages)}
              </span>
              <div className="flex items-center gap-1.5">
                <Button
                  variant="secondary"
                  size="xs"
                  disabled={page <= 1 || loading}
                  onClick={() => setPage((p) => Math.max(1, p - 1))}
                >
                  <ChevronLeft className="h-3.5 w-3.5" />
                  Prev
                </Button>
                <Button
                  variant="secondary"
                  size="xs"
                  disabled={page >= data.totalPages || loading}
                  onClick={() => setPage((p) => p + 1)}
                >
                  Next
                  <ChevronRight className="h-3.5 w-3.5" />
                </Button>
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
