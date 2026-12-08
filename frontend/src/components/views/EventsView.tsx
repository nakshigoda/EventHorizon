import { useCallback, useEffect, useState } from "react";
import { ChevronLeft, ChevronRight, Loader2, Plus, RotateCcw, Search } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input, Select } from "@/components/ui/form-controls";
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
  getEventSeverityTone,
  getProcessingStatusTone,
} from "@/lib/formatters";
import type {
  EventSeverity,
  EventSummaryDto,
  PagedResult,
  ProcessingStatus,
  UserRole,
} from "@/types/api";

interface EventsViewProps {
  userRole: UserRole;
  refreshToken: number;
  onInspectEvent: (eventId: string) => void;
  onOpenSubmitDrawer: () => void;
  onRetrySuccess: (eventId: string) => void;
  onErrorNotice: (message: string) => void;
}

const STATUSES: ProcessingStatus[] = [
  "Pending",
  "Processing",
  "Processed",
  "Failed",
  "DeadLettered",
];
const SEVERITIES: EventSeverity[] = ["Info", "Low", "Medium", "High", "Critical"];

export function EventsView({
  userRole,
  refreshToken,
  onInspectEvent,
  onOpenSubmitDrawer,
  onRetrySuccess,
  onErrorNotice,
}: EventsViewProps) {
  const canOperate = userRole === "Admin" || userRole === "SecurityAnalyst";
  const [statusFilter, setStatusFilter] = useState<ProcessingStatus | "">("");
  const [severityFilter, setSeverityFilter] = useState<EventSeverity | "">("");
  const [eventTypeFilter, setEventTypeFilter] = useState("");
  const [sourceFilter, setSourceFilter] = useState("");
  const [page, setPage] = useState(1);

  const [data, setData] = useState<PagedResult<EventSummaryDto> | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [retryingId, setRetryingId] = useState<string | null>(null);

  const fetchEvents = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const result = await apiClient.listEvents({
        status: statusFilter || undefined,
        severity: severityFilter || undefined,
        eventType: eventTypeFilter || undefined,
        source: sourceFilter || undefined,
        page,
        pageSize: 20,
      });
      setData(result);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load events.");
    } finally {
      setLoading(false);
    }
  }, [statusFilter, severityFilter, eventTypeFilter, sourceFilter, page]);

  useEffect(() => {
    void fetchEvents();
  }, [fetchEvents, refreshToken]);

  const handleQuickRetry = async (eventId: string) => {
    setRetryingId(eventId);
    try {
      await apiClient.retryEvent(eventId);
      onRetrySuccess(eventId);
      await fetchEvents();
    } catch (err) {
      onErrorNotice(err instanceof Error ? err.message : "Failed to requeue event.");
    } finally {
      setRetryingId(null);
    }
  };

  const resetFilters = () => {
    setStatusFilter("");
    setSeverityFilter("");
    setEventTypeFilter("");
    setSourceFilter("");
    setPage(1);
  };

  const hasFilters = Boolean(statusFilter || severityFilter || eventTypeFilter || sourceFilter);
  const items = data?.items ?? [];

  return (
    <div className="eh-fade-in space-y-6">
      {/* Flush Architectural Filter Strip */}
      <div className="border-y border-[#2D2132] bg-[#18131E] px-4 py-3.5">
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3 items-center">
          <Select
            aria-label="Filter by processing status"
            value={statusFilter}
            onChange={(e) => {
              setStatusFilter(e.target.value as ProcessingStatus | "");
              setPage(1);
            }}
          >
            <option value="">Status: All</option>
            {STATUSES.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </Select>

          <Select
            aria-label="Filter by severity"
            value={severityFilter}
            onChange={(e) => {
              setSeverityFilter(e.target.value as EventSeverity | "");
              setPage(1);
            }}
          >
            <option value="">Severity: All</option>
            {SEVERITIES.map((s) => (
              <option key={s} value={s}>
                {s}
              </option>
            ))}
          </Select>

          <div className="relative">
            <Search className="pointer-events-none absolute left-3 top-2.5 h-3.5 w-3.5 text-[#A88EAF]/65" />
            <Input
              aria-label="Exact event type filter"
              value={eventTypeFilter}
              onChange={(e) => {
                setEventTypeFilter(e.target.value);
                setPage(1);
              }}
              placeholder="Exact EventType…"
              className="pl-8 font-mono"
            />
          </div>

          <Input
            aria-label="Exact source filter"
            value={sourceFilter}
            onChange={(e) => {
              setSourceFilter(e.target.value);
              setPage(1);
            }}
            placeholder="Exact Source…"
          />

          <div className="flex items-center justify-between lg:justify-end gap-2">
            <span className="font-mono text-[11px] text-[#A88EAF] lg:hidden">
              {data ? `${data.totalCount} total` : "—"}
            </span>
            {hasFilters && (
              <Button variant="ghost" size="sm" onClick={resetFilters}>
                Clear
              </Button>
            )}
            {canOperate && (
              <Button variant="secondary" size="sm" onClick={onOpenSubmitDrawer}>
                <Plus className="h-3.5 w-3.5" />
                Ingest
              </Button>
            )}
          </div>
        </div>
      </div>

      {error ? (
        <div className="border-l-2 border-[#C47C82] bg-[#1B1521] p-5 text-xs text-[#C47C82]">
          {error}
        </div>
      ) : loading && !data ? (
        <div className="border-y border-[#2D2132] py-16 flex items-center justify-center gap-2.5 text-xs text-[#A88EAF]">
          <Loader2 className="h-4 w-4 animate-spin" />
          Querying telemetry ledger...
        </div>
      ) : items.length === 0 ? (
        <div className="border-y border-dashed border-[#332437] py-16 text-center space-y-3">
          <div className="font-serif text-2xl text-[#D8C8DC]">
            {hasFilters ? "No matching events found" : "Event stream is empty"}
          </div>
          <p className="text-xs text-[#A88EAF] max-w-md mx-auto leading-relaxed">
            {hasFilters
              ? "EventType and Source perform exact database matching. Clear filters to return to the full stream."
              : "Ingest an event to trace asynchronous worker claims, rule evaluation, and attempt logging."}
          </p>
          <div className="pt-2">
            {hasFilters ? (
              <Button variant="secondary" size="sm" onClick={resetFilters}>
                Reset Filters
              </Button>
            ) : canOperate ? (
              <Button variant="default" size="sm" onClick={onOpenSubmitDrawer}>
                <Plus className="h-3.5 w-3.5" />
                Submit First Event
              </Button>
            ) : null}
          </div>
        </div>
      ) : (
        <div className="border-y border-[#2D2132]">
          <Table>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>Event Type</TableHead>
                <TableHead>Source</TableHead>
                <TableHead>Severity</TableHead>
                <TableHead>Subject / IP</TableHead>
                <TableHead>Status</TableHead>
                <TableHead>Attempts</TableHead>
                <TableHead>Received</TableHead>
                <TableHead className="text-right">Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {items.map((ev) => {
                const canRetry =
                  ev.processingStatus === "Failed" || ev.processingStatus === "DeadLettered";
                return (
                  <TableRow
                    key={ev.id}
                    className="cursor-pointer"
                    onClick={() => onInspectEvent(ev.id)}
                  >
                    <TableCell className="font-mono text-xs font-medium text-[#E9E1E8]">
                      {ev.eventType}
                    </TableCell>
                    <TableCell className="text-[#A88EAF]">{ev.source}</TableCell>
                    <TableCell>
                      <Badge appearance="inline" variant={getEventSeverityTone(ev.severity)}>
                        {ev.severity}
                      </Badge>
                    </TableCell>
                    <TableCell className="font-mono text-[11px] text-[#A88EAF]">
                      {[ev.actor, ev.target, ev.ipAddress].filter(Boolean).join(" · ") || "—"}
                    </TableCell>
                    <TableCell>
                      <Badge
                        appearance="inline"
                        variant={getProcessingStatusTone(ev.processingStatus)}
                        dot
                      >
                        {ev.processingStatus}
                      </Badge>
                    </TableCell>
                    <TableCell className="font-mono text-xs tabular-nums text-[#A88EAF]">
                      {ev.retryCount}/{ev.maxRetries}
                    </TableCell>
                    <TableCell className="font-mono text-[11px] text-[#A88EAF]">
                      {formatTimestamp(ev.receivedAt)}
                    </TableCell>
                    <TableCell
                      className="text-right"
                      onClick={(e) => e.stopPropagation()}
                    >
                      <div className="inline-flex items-center gap-1.5">
                        {canOperate && canRetry && (
                          <Button
                            variant="amber"
                            size="xs"
                            disabled={retryingId === ev.id}
                            onClick={() => void handleQuickRetry(ev.id)}
                          >
                            {retryingId === ev.id ? (
                              <Loader2 className="h-3 w-3 animate-spin" />
                            ) : (
                              <RotateCcw className="h-3 w-3" />
                            )}
                            Retry
                          </Button>
                        )}
                        <Button
                          variant="ghost"
                          size="xs"
                          onClick={() => onInspectEvent(ev.id)}
                        >
                          Dossier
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
                {items.length} of {data.totalCount.toLocaleString()} events · Page {data.page} of{" "}
                {Math.max(1, data.totalPages)}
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
