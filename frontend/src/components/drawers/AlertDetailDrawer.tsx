import { useCallback, useEffect, useState } from "react";
import { ArrowUpRight, Loader2 } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Drawer } from "@/components/ui/drawer";
import { Textarea } from "@/components/ui/form-controls";
import { apiClient } from "@/lib/api";
import {
  formatShortId,
  formatTimestamp,
  getAlertSeverityTone,
  getAlertStatusTone,
} from "@/lib/formatters";
import type { AlertDetailDto, AlertStatus } from "@/types/api";

interface AlertDetailDrawerProps {
  alertId: string | null;
  onClose: () => void;
  onUpdated: (alert: AlertDetailDto) => void;
  onInspectEvent: (eventId: string) => void;
}

const ALLOWED_TRANSITIONS: Record<
  AlertStatus,
  { status: AlertStatus; label: string; variant: "default" | "secondary" | "amber" | "destructive" }[]
> = {
  Open: [
    { status: "Acknowledged", label: "Acknowledge", variant: "amber" },
    { status: "Investigating", label: "Investigate", variant: "secondary" },
    { status: "Resolved", label: "Resolve", variant: "default" },
    { status: "Dismissed", label: "Dismiss", variant: "destructive" },
  ],
  Acknowledged: [
    { status: "Investigating", label: "Investigate", variant: "secondary" },
    { status: "Resolved", label: "Resolve", variant: "default" },
    { status: "Dismissed", label: "Dismiss", variant: "destructive" },
  ],
  Investigating: [
    { status: "Acknowledged", label: "Acknowledge", variant: "amber" },
    { status: "Resolved", label: "Resolve", variant: "default" },
    { status: "Dismissed", label: "Dismiss", variant: "destructive" },
  ],
  Resolved: [
    { status: "Investigating", label: "Reopen · Investigating", variant: "amber" },
    { status: "Open", label: "Reopen · Open", variant: "secondary" },
  ],
  Dismissed: [{ status: "Open", label: "Reopen · Open", variant: "secondary" }],
};

export function AlertDetailDrawer({
  alertId,
  onClose,
  onUpdated,
  onInspectEvent,
}: AlertDetailDrawerProps) {
  const [detail, setDetail] = useState<AlertDetailDto | null>(null);
  const [notes, setNotes] = useState("");
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const loadDetail = useCallback(async (id: string) => {
    setLoading(true);
    setError(null);
    try {
      const data = await apiClient.getAlertById(id);
      setDetail(data);
      setNotes(data.resolutionNotes ?? "");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load alert details.");
      setDetail(null);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    if (!alertId) {
      setDetail(null);
      setNotes("");
      setError(null);
      return;
    }
    void loadDetail(alertId);
  }, [alertId, loadDetail]);

  const handleTransition = async (targetStatus: AlertStatus) => {
    if (!detail) return;
    setSaving(true);
    setError(null);
    try {
      const updated = await apiClient.updateAlertStatus(detail.id, {
        status: targetStatus,
        resolutionNotes: notes.trim() || null,
      });
      setDetail(updated);
      setNotes(updated.resolutionNotes ?? "");
      onUpdated(updated);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to update alert status.");
    } finally {
      setSaving(false);
    }
  };

  const transitions = detail ? ALLOWED_TRANSITIONS[detail.status] : [];

  return (
    <Drawer
      open={alertId !== null}
      onClose={onClose}
      eyebrow="Incident Triage // Security Alert"
      title={detail?.title ?? "Loading Alert..."}
      subtitle={detail ? `Triggered by rule: ${detail.ruleName}` : undefined}
      widthClass="max-w-2xl"
      footer={
        detail ? (
          <div className="flex flex-wrap items-center justify-between gap-2">
            <Button
              type="button"
              variant="ghost"
              size="sm"
              disabled={saving}
              onClick={() => void handleTransition(detail.status)}
            >
              Save Notes
            </Button>
            <div className="flex flex-wrap items-center gap-2">
              {transitions.map((action) => (
                <Button
                  key={action.status}
                  type="button"
                  variant={action.variant}
                  size="sm"
                  disabled={saving}
                  onClick={() => void handleTransition(action.status)}
                >
                  {saving && <Loader2 className="h-3 w-3 animate-spin" />}
                  {action.label}
                </Button>
              ))}
            </div>
          </div>
        ) : undefined
      }
    >
      {loading && (
        <div className="flex items-center gap-2.5 py-16 justify-center text-xs text-[#A88EAF]">
          <Loader2 className="h-4 w-4 animate-spin" />
          Loading incident dossier...
        </div>
      )}

      {!loading && error && (
        <div className="border-l-2 border-[#C47C82] bg-[#C47C82]/10 p-4 text-xs text-[#C47C82] mb-4">
          {error}
        </div>
      )}

      {!loading && detail && (
        <div className="space-y-6">
          <div className="flex flex-wrap items-center gap-2">
            <Badge variant={getAlertSeverityTone(detail.severity)} dot>
              Severity · {detail.severity}
            </Badge>
            <Badge variant={getAlertStatusTone(detail.status)} dot>
              Status · {detail.status}
            </Badge>
            <Badge variant="muted">
              {detail.correlatedEventIds.length} correlated event
              {detail.correlatedEventIds.length === 1 ? "" : "s"}
            </Badge>
          </div>

          <div className="border-l-2 border-[#A88EAF]/50 bg-[#141018] px-4 py-3.5 space-y-1.5">
            <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              Detection Summary
            </div>
            <p className="text-[13px] leading-relaxed text-[#E9E1E8]">{detail.description}</p>
          </div>

          <div className="grid grid-cols-2 border border-[#2D2132] bg-[#141018] divide-x divide-y divide-[#291E2D] text-xs">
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
                Created
              </div>
              <div className="mt-1 font-mono text-[11px] text-[#D8C8DC]">
                {formatTimestamp(detail.createdAt)}
              </div>
            </div>
            <div className="p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                Acknowledged
              </div>
              <div className="mt-1 font-mono text-[11px] text-[#D8C8DC]">
                {formatTimestamp(detail.acknowledgedAt)}
              </div>
            </div>
            <div className="p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                Resolved
              </div>
              <div className="mt-1 font-mono text-[11px] text-[#D8C8DC]">
                {formatTimestamp(detail.resolvedAt)}
              </div>
            </div>
            <div className="col-span-2 p-3.5">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]">
                Deduplication Fingerprint
              </div>
              <div className="mt-1 font-mono text-[11px] text-[#A88EAF] break-all">
                {detail.fingerprint ?? "—"}
              </div>
            </div>
          </div>

          <label className="block space-y-2">
            <span className="font-mono text-[10px] font-medium uppercase tracking-[0.14em] text-[#A88EAF]">
              Investigation &amp; Resolution Notes
            </span>
            <Textarea
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              rows={4}
              maxLength={2000}
              placeholder="Document investigation findings, containment actions, or dismissal rationale..."
            />
          </label>

          <div className="border-t border-[#291E2D] pt-5 space-y-3">
            <div className="font-mono text-[10px] font-medium uppercase tracking-[0.14em] text-[#A88EAF]">
              Correlated Events ({detail.correlatedEventIds.length})
            </div>
            {detail.correlatedEventIds.length === 0 ? (
              <div className="text-xs text-[#A88EAF]">No linked events recorded.</div>
            ) : (
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                {detail.correlatedEventIds.map((evId) => (
                  <button
                    key={evId}
                    type="button"
                    onClick={() => onInspectEvent(evId)}
                    className="group flex items-center justify-between border border-[#2D2132] bg-[#141018] px-3.5 py-2.5 font-mono text-[11px] text-[#D8C8DC] transition-colors hover:border-[#A88EAF]/55 hover:bg-[#241B29] cursor-pointer"
                  >
                    <span>
                      {formatShortId(evId)}…
                      {detail.triggeringEventId === evId && (
                        <span className="ml-2 text-[9.5px] uppercase tracking-[0.1em] text-[#D6A66F]">
                          Trigger
                        </span>
                      )}
                    </span>
                    <ArrowUpRight className="h-3.5 w-3.5 text-[#A88EAF] group-hover:text-[#E9E1E8]" />
                  </button>
                ))}
              </div>
            )}
          </div>
        </div>
      )}
    </Drawer>
  );
}
