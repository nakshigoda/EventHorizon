import { useCallback, useEffect, useState } from "react";
import { Loader2, RotateCcw } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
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
  formatDurationMs,
  formatTimestamp,
  getProcessingStatusTone,
} from "@/lib/formatters";
import type { EventSummaryDto, ProcessingHealthDto, UserRole } from "@/types/api";

interface ProcessingViewProps {
  userRole: UserRole;
  health: ProcessingHealthDto | null;
  refreshToken: number;
  errorMessage: string | null;
  onInspectEvent: (eventId: string) => void;
  onRetrySuccess: (eventId: string) => void;
  onErrorNotice: (message: string) => void;
}

export function ProcessingView({
  userRole,
  health,
  refreshToken,
  errorMessage,
  onInspectEvent,
  onRetrySuccess,
  onErrorNotice,
}: ProcessingViewProps) {
  const canOperate = userRole === "Admin" || userRole === "SecurityAnalyst";
  const [queueEvents, setQueueEvents] = useState<EventSummaryDto[]>([]);
  const [loadingQueue, setLoadingQueue] = useState(false);
  const [retryingId, setRetryingId] = useState<string | null>(null);

  const loadRetryQueue = useCallback(async () => {
    setLoadingQueue(true);
    try {
      const [failedRes, deadLetterRes, pendingRes] = await Promise.all([
        apiClient.listEvents({ status: "Failed", page: 1, pageSize: 25 }),
        apiClient.listEvents({ status: "DeadLettered", page: 1, pageSize: 25 }),
        apiClient.listEvents({ status: "Pending", page: 1, pageSize: 15 }),
      ]);
      setQueueEvents([
        ...deadLetterRes.items,
        ...failedRes.items,
        ...pendingRes.items,
      ]);
    } catch {
      setQueueEvents([]);
    } finally {
      setLoadingQueue(false);
    }
  }, []);

  useEffect(() => {
    void loadRetryQueue();
  }, [loadRetryQueue, refreshToken]);

  const handleRetry = async (eventId: string) => {
    setRetryingId(eventId);
    try {
      await apiClient.retryEvent(eventId);
      onRetrySuccess(eventId);
      await loadRetryQueue();
    } catch (err) {
      onErrorNotice(err instanceof Error ? err.message : "Failed to requeue event.");
    } finally {
      setRetryingId(null);
    }
  };

  const fmt = (value: number | undefined) =>
    value === undefined ? "—" : value.toLocaleString();

  const totalAttempts = health?.totalAttempts ?? 0;
  const failedAttempts = health?.failedAttempts ?? 0;
  const succeededAttempts = Math.max(0, totalAttempts - failedAttempts);
  const successRatePct =
    totalAttempts > 0 ? (succeededAttempts / totalAttempts) * 100 : null;

  return (
    <div className="eh-fade-in space-y-8">
      {errorMessage && (
        <div className="border-l-2 border-[#C47C82] bg-[#1B1521] p-4 text-xs text-[#C47C82]">
          {errorMessage}
        </div>
      )}

      {/* Worker Health Band */}
      <section className="border-y border-[#2D2132] bg-[#17121B]/65">
        <div className="grid grid-cols-2 lg:grid-cols-5 divide-y sm:divide-y-0 sm:divide-x divide-[#2D2132]">
          <div className="px-5 py-5 space-y-1.5">
            <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              Total Attempts
            </div>
            <div className="font-serif text-[32px] leading-none text-[#E9E1E8] tabular-nums">
              {fmt(health?.totalAttempts)}
            </div>
          </div>

          <div className="px-5 py-5 space-y-1.5">
            <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              Success Ratio
            </div>
            <div className="font-serif text-[32px] leading-none text-[#D8C8DC] tabular-nums">
              {successRatePct !== null ? `${successRatePct.toFixed(1)}%` : "—"}
            </div>
          </div>

          <div className="px-5 py-5 space-y-1.5">
            <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              Failed / Retried
            </div>
            <div className="font-serif text-[32px] leading-none text-[#C47C82] tabular-nums">
              {fmt(health?.failedAttempts)}
            </div>
          </div>

          <div className="px-5 py-5 space-y-1.5">
            <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              Mean Duration
            </div>
            <div className="font-serif text-[32px] leading-none text-[#E9E1E8] tabular-nums">
              {formatDurationMs(health?.averageDurationMs)}
            </div>
          </div>

          <div className="px-5 py-5 space-y-1.5 col-span-2 lg:col-span-1">
            <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              Last Processed
            </div>
            <div className="font-mono text-xs text-[#D8C8DC] pt-2">
              {formatTimestamp(health?.lastProcessedAt)}
            </div>
          </div>
        </div>

        {/* Attempt Outcome Proportional Bar */}
        <div className="border-t border-[#291E2D] px-5 py-3 flex items-center gap-4">
          <span className="font-mono text-[10px] uppercase tracking-[0.12em] text-[#A88EAF] shrink-0">
            Attempt Reliability
          </span>
          <div className="flex-1 h-1.5 bg-[#1C1621] flex overflow-hidden">
            {totalAttempts > 0 ? (
              <>
                <div
                  className="bg-[#D8C8DC]"
                  style={{ width: `${(succeededAttempts / totalAttempts) * 100}%` }}
                  title={`Succeeded: ${succeededAttempts}`}
                />
                <div
                  className="bg-[#C47C82]"
                  style={{ width: `${(failedAttempts / totalAttempts) * 100}%` }}
                  title={`Failed/Retried: ${failedAttempts}`}
                />
              </>
            ) : (
              <div className="w-full bg-[#2B1F30]/60" />
            )}
          </div>
          <span className="font-mono text-[11px] text-[#A88EAF] shrink-0">
            {succeededAttempts} ok · {failedAttempts} fault
          </span>
        </div>
      </section>

      {/* Retry & Dead-Letter Queue */}
      <section className="space-y-4">
        <div className="flex flex-wrap items-end justify-between gap-3 border-b border-[#2D2132] pb-3.5">
          <div>
            <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
              Backoff &amp; Recovery Ledger
            </div>
            <h3 className="mt-1 font-serif text-2xl tracking-[-0.015em] text-[#E9E1E8]">
              Active Queue, Retries &amp; Dead-Lettered Events
            </h3>
          </div>
          <span className="font-mono text-[11px] text-[#A88EAF]">
            {queueEvents.length} item(s)
          </span>
        </div>

        {loadingQueue && queueEvents.length === 0 ? (
          <div className="border-y border-[#2D2132] py-14 flex items-center justify-center gap-2 text-xs text-[#A88EAF]">
            <Loader2 className="h-4 w-4 animate-spin" />
            Inspecting retry and dead-letter queues...
          </div>
        ) : queueEvents.length === 0 ? (
          <div className="border-y border-dashed border-[#332437] py-12 text-center space-y-1.5">
            <div className="font-serif text-2xl text-[#D8C8DC]">All queues clear</div>
            <p className="text-xs text-[#A88EAF]">
              No pending, failed, or dead-lettered events require intervention.
            </p>
          </div>
        ) : (
          <div className="border-y border-[#2D2132]">
            <Table>
              <TableHeader>
                <TableRow className="hover:bg-transparent">
                  <TableHead>Event Type</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead>Attempts</TableHead>
                  <TableHead>Last Diagnostic</TableHead>
                  <TableHead>Received</TableHead>
                  <TableHead className="text-right">Recovery</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {queueEvents.map((ev) => {
                  const canRetry =
                    ev.processingStatus === "Failed" || ev.processingStatus === "DeadLettered";
                  return (
                    <TableRow
                      key={ev.id}
                      className="cursor-pointer"
                      onClick={() => onInspectEvent(ev.id)}
                    >
                      <TableCell className="font-mono text-xs text-[#E9E1E8]">
                        {ev.eventType}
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
                      <TableCell className="max-w-xs truncate font-mono text-[11px] text-[#C47C82]">
                        {ev.lastError ?? "—"}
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
                              onClick={() => void handleRetry(ev.id)}
                            >
                              {retryingId === ev.id ? (
                                <Loader2 className="h-3 w-3 animate-spin" />
                              ) : (
                                <RotateCcw className="h-3 w-3" />
                              )}
                              Retry Now
                            </Button>
                          )}
                          <Button
                            variant="ghost"
                            size="xs"
                            onClick={() => onInspectEvent(ev.id)}
                          >
                            Attempts
                          </Button>
                        </div>
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          </div>
        )}
      </section>
    </div>
  );
}
