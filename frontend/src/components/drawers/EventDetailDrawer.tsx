import { useCallback, useEffect, useState } from "react";
import { Check, Copy, Loader2, RotateCcw } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Drawer } from "@/components/ui/drawer";
import { apiClient } from "@/lib/api";
import {
  formatDurationMs,
  formatJsonPretty,
  formatTimestamp,
  getAttemptOutcomeTone,
  getEventSeverityTone,
  getProcessingStatusTone,
} from "@/lib/formatters";
import type { EventDetailDto, UserRole } from "@/types/api";

interface EventDetailDrawerProps {
  userRole: UserRole;
  eventId: string | null;
  onClose: () => void;
  onRetried: (eventId: string) => void;
}

export function EventDetailDrawer({
  userRole,
  eventId,
  onClose,
  onRetried,
}: EventDetailDrawerProps) {
  const canOperate = userRole === "Admin" || userRole === "SecurityAnalyst";
  const [detail, setDetail] = useState<EventDetailDto | null>(null);
  const [loading, setLoading] = useState(false);
  const [retrying, setRetrying] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);

  const loadDetail = useCallback(async (id: string) => {
    setLoading(true);
    setError(null);
    try {
      const data = await apiClient.getEventById(id);
      setDetail(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load event detail.");
      setDetail(null);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    if (!eventId) {
      setDetail(null);
      setError(null);
      return;
    }
    void loadDetail(eventId);
  }, [eventId, loadDetail]);

  const handleRetry = async () => {
    if (!detail) return;
    setRetrying(true);
    setError(null);
    try {
      await apiClient.retryEvent(detail.id);
      await loadDetail(detail.id);
      onRetried(detail.id);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to requeue event.");
    } finally {
      setRetrying(false);
    }
  };

  const handleCopyPayload = async () => {
    if (!detail) return;
    try {
      await navigator.clipboard.writeText(formatJsonPretty(detail.payloadJson));
      setCopied(true);
      setTimeout(() => setCopied(false), 1800);
    } catch {
      // Clipboard unavailable
    }
  };

  const canRetry =
    detail?.processingStatus === "Failed" || detail?.processingStatus === "DeadLettered";

  const maxDuration = Math.max(
    1,
    ...(detail?.attempts.map((a) => a.durationMs ?? 0) ?? [1])
  );

  return (
    <Drawer
      open={eventId !== null}
      onClose={onClose}
      eyebrow="Telemetry Dossier // Event Record"
      title={detail?.eventType ?? "Loading Event..."}
      subtitle={eventId ? `UUID ${eventId}` : undefined}
      widthClass="max-w-2xl"
      footer={
        detail ? (
          <div className="flex flex-wrap items-center justify-between gap-3">
            <span className="font-mono text-[11px] text-[#A88EAF]">
              {canRetry
                ? "Eligible for manual requeue · resets retry count to 0"
                : `Status ${detail.processingStatus} cannot be manually requeued`}
            </span>
            <div className="flex items-center gap-2">
              <Button variant="ghost" size="sm" onClick={onClose}>
                Close
              </Button>
              <Button
                variant={canRetry && canOperate ? "amber" : "secondary"}
                size="sm"
                disabled={!canRetry || !canOperate || retrying}
                onClick={() => void handleRetry()}
              >
                {retrying ? (
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                ) : (
                  <RotateCcw className="h-3.5 w-3.5" />
                )}
                {retrying ? "Requeuing..." : "Retry Event"}
              </Button>
            </div>
          </div>
        ) : undefined
      }
    >
      {loading && (
        <div className="flex items-center gap-2.5 py-16 justify-center text-xs text-[#A88EAF]">
          <Loader2 className="h-4 w-4 animate-spin" />
          Loading event telemetry and attempt ledger...
        </div>
      )}

      {!loading && error && (
        <div className="border-l-2 border-[#C47C82] bg-[#C47C82]/10 p-4 space-y-2">
          <div className="font-mono text-[10px] uppercase tracking-[0.12em] text-[#C47C82]">
            Load Error
          </div>
          <p className="text-xs text-[#E9E1E8]">{error}</p>
          {eventId && (
            <Button variant="secondary" size="xs" onClick={() => void loadDetail(eventId)}>
              Reload
            </Button>
          )}
        </div>
      )}

      {!loading && detail && (
        <div className="space-y-6">
          <div className="flex flex-wrap items-center gap-2">
            <Badge variant={getEventSeverityTone(detail.severity)} dot>
              Severity · {detail.severity}
            </Badge>
            <Badge variant={getProcessingStatusTone(detail.processingStatus)} dot>
              State · {detail.processingStatus}
            </Badge>
            <Badge variant="muted">
              Retries {detail.retryCount}/{detail.maxRetries}
            </Badge>
          </div>

          {detail.lastError && (
            <div className="border-l-2 border-[#C47C82] bg-[#141018] px-4 py-3 space-y-1">
              <div className="font-mono text-[10px] uppercase tracking-[0.12em] text-[#C47C82]">
                Last Failure Diagnostic
              </div>
              <p className="font-mono text-xs text-[#E9E1E8] break-words">{detail.lastError}</p>
            </div>
          )}

          {/* Hairline Dossier Grid */}
          <div className="grid grid-cols-2 sm:grid-cols-3 border border-[#2D2132] bg-[#141018] divide-x divide-y divide-[#291E2D] text-xs">
            <div className="p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                Source
              </div>
              <div className="mt-1 text-[#E9E1E8] break-words">{detail.source}</div>
            </div>
            <div className="p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                Actor
              </div>
              <div className="mt-1 font-mono text-[#E9E1E8] break-words">
                {detail.actor ?? "—"}
              </div>
            </div>
            <div className="p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                Target
              </div>
              <div className="mt-1 font-mono text-[#E9E1E8] break-words">
                {detail.target ?? "—"}
              </div>
            </div>
            <div className="p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                IP Address
              </div>
              <div className="mt-1 font-mono text-[#E9E1E8]">{detail.ipAddress ?? "—"}</div>
            </div>
            <div className="p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                Correlation
              </div>
              <div className="mt-1 font-mono text-[#E9E1E8] break-all">
                {detail.correlationId ?? "—"}
              </div>
            </div>
            <div className="p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                Next Retry
              </div>
              <div className="mt-1 font-mono text-[#D6A66F]">
                {formatTimestamp(detail.nextRetryAt)}
              </div>
            </div>
            <div className="p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                Occurred
              </div>
              <div className="mt-1 font-mono text-[11px] text-[#D8C8DC]">
                {formatTimestamp(detail.occurredAt)}
              </div>
            </div>
            <div className="p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                Received
              </div>
              <div className="mt-1 font-mono text-[11px] text-[#D8C8DC]">
                {formatTimestamp(detail.receivedAt)}
              </div>
            </div>
            <div className="p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                Processed
              </div>
              <div className="mt-1 font-mono text-[11px] text-[#D8C8DC]">
                {formatTimestamp(detail.processedAt)}
              </div>
            </div>
          </div>

          <div className="space-y-2">
            <div className="flex items-center justify-between">
              <h4 className="font-mono text-[10px] font-medium uppercase tracking-[0.14em] text-[#A88EAF]">
                Structured Payload
              </h4>
              <button
                type="button"
                onClick={() => void handleCopyPayload()}
                className="inline-flex items-center gap-1.5 font-mono text-[10px] uppercase tracking-[0.08em] text-[#A88EAF] hover:text-[#E9E1E8] cursor-pointer"
              >
                {copied ? <Check className="h-3 w-3" /> : <Copy className="h-3 w-3" />}
                {copied ? "Copied" : "Copy JSON"}
              </button>
            </div>
            <pre className="overflow-x-auto border border-[#2D2132] bg-[#110D14] p-4 font-mono text-[11px] leading-relaxed text-[#D8C8DC]">
              {formatJsonPretty(detail.payloadJson)}
            </pre>
          </div>

          <div className="border-t border-[#291E2D] pt-5 space-y-3">
            <div className="flex items-center justify-between">
              <h4 className="font-mono text-[10px] font-medium uppercase tracking-[0.14em] text-[#A88EAF]">
                Processing Attempt Timeline
              </h4>
              <span className="font-mono text-[11px] text-[#A88EAF]">
                {detail.attempts.length} recorded
              </span>
            </div>

            {detail.attempts.length === 0 ? (
              <div className="border border-dashed border-[#332437] bg-[#141018]/60 px-4 py-5 text-xs text-[#A88EAF]">
                No worker execution attempts logged yet. Awaiting next poll interval.
              </div>
            ) : (
              <div className="relative pl-5 space-y-2.5">
                <div
                  className="pointer-events-none absolute left-[7px] top-2 bottom-2 w-px bg-[#332437]"
                  aria-hidden="true"
                />
                {detail.attempts.map((attempt) => {
                  const pct =
                    attempt.durationMs !== null
                      ? Math.max(8, Math.round((attempt.durationMs / maxDuration) * 100))
                      : 0;
                  return (
                    <div
                      key={attempt.id}
                      className="relative border border-[#2D2132] bg-[#141018] p-3.5 space-y-2"
                    >
                      <span
                        className="absolute -left-[17px] top-4 h-2 w-2 rotate-45 border border-[#A88EAF] bg-[#1B1521]"
                        aria-hidden="true"
                      />
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <div className="flex items-center gap-2.5">
                          <span className="font-mono text-xs font-medium text-[#E9E1E8]">
                            Attempt #{attempt.attemptNumber}
                          </span>
                          <Badge appearance="inline" variant={getAttemptOutcomeTone(attempt.outcome)} dot>
                            {attempt.outcome}
                          </Badge>
                        </div>
                        <span className="font-mono text-[11px] text-[#D8C8DC]">
                          {formatDurationMs(attempt.durationMs)}
                        </span>
                      </div>

                      {attempt.durationMs !== null && (
                        <div className="h-[2px] w-full bg-[#241B29]">
                          <div
                            className="h-full bg-[#A88EAF]/65"
                            style={{ width: `${pct}%` }}
                          />
                        </div>
                      )}

                      <div className="flex flex-wrap gap-x-4 gap-y-1 font-mono text-[10px] text-[#A88EAF]">
                        <span>Worker {attempt.workerInstance}</span>
                        <span>Start {formatTimestamp(attempt.startedAt)}</span>
                        <span>End {formatTimestamp(attempt.completedAt)}</span>
                      </div>

                      {attempt.errorMessage && (
                        <div className="border-l border-[#C47C82]/70 pl-2.5 font-mono text-[11px] text-[#C47C82]">
                          {attempt.errorMessage}
                        </div>
                      )}
                    </div>
                  );
                })}
              </div>
            )}
          </div>
        </div>
      )}
    </Drawer>
  );
}
