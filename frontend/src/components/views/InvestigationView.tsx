import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import {
  ArrowLeft,
  ChevronDown,
  ChevronRight,
  Clock,
  Loader2,
  MessageSquarePlus,
  ShieldCheck,
} from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Textarea } from "@/components/ui/form-controls";
import { apiClient } from "@/lib/api";
import {
  formatDurationMs,
  formatJsonPretty,
  formatRelativeTime,
  formatShortId,
  formatTimestamp,
  getAlertSeverityTone,
  getAlertStatusTone,
  getAttemptOutcomeTone,
  getEventSeverityTone,
  getProcessingStatusTone,
} from "@/lib/formatters";
import type {
  AlertDetailDto,
  AlertInvestigationDto,
  AlertStatus,
  UserRole,
} from "@/types/api";

interface InvestigationViewProps {
  alertId: string;
  userRole: UserRole;
  refreshToken: number;
  onBack: () => void;
  onInspectEvent: (eventId: string) => void;
  onAlertUpdated: (alert: AlertDetailDto) => void;
  onSuccessNotice: (message: string) => void;
  onErrorNotice: (message: string) => void;
}

const ALLOWED_TRANSITIONS: Record<AlertStatus, { target: AlertStatus; label: string }[]> = {
  Open: [
    { target: "Acknowledged", label: "Acknowledge" },
    { target: "Investigating", label: "Start Investigation" },
    { target: "Resolved", label: "Resolve Alert" },
    { target: "Dismissed", label: "Dismiss" },
  ],
  Acknowledged: [
    { target: "Investigating", label: "Start Investigation" },
    { target: "Resolved", label: "Resolve Alert" },
    { target: "Dismissed", label: "Dismiss" },
  ],
  Investigating: [
    { target: "Resolved", label: "Resolve Alert" },
    { target: "Dismissed", label: "Dismiss" },
  ],
  Resolved: [{ target: "Investigating", label: "Reopen Investigation" }],
  Dismissed: [{ target: "Open", label: "Reopen Alert" }],
};

export function InvestigationView({
  alertId,
  userRole,
  refreshToken,
  onBack,
  onInspectEvent,
  onAlertUpdated,
  onSuccessNotice,
  onErrorNotice,
}: InvestigationViewProps) {
  const canOperate = userRole === "Admin" || userRole === "SecurityAnalyst";

  const [data, setData] = useState<AlertInvestigationDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [resolutionNotes, setResolutionNotes] = useState("");
  const [updatingStatus, setUpdatingStatus] = useState(false);

  const [noteInput, setNoteInput] = useState("");
  const [savingNote, setSavingNote] = useState(false);
  const [expandedEventIds, setExpandedEventIds] = useState<Record<string, boolean>>({});

  const loadInvestigation = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const result = await apiClient.getAlertInvestigation(alertId);
      setData(result);
      setResolutionNotes(result.alert.resolutionNotes ?? "");
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Failed to load alert investigation workspace."
      );
    } finally {
      setLoading(false);
    }
  }, [alertId]);

  useEffect(() => {
    void loadInvestigation();
  }, [loadInvestigation, refreshToken]);

  const attribution = useMemo(() => {
    const events = data?.correlatedEvents ?? [];
    const actors = Array.from(
      new Set(events.map((e) => e.actor).filter((x): x is string => Boolean(x)))
    );
    const targets = Array.from(
      new Set(events.map((e) => e.target).filter((x): x is string => Boolean(x)))
    );
    const ips = Array.from(
      new Set(events.map((e) => e.ipAddress).filter((x): x is string => Boolean(x)))
    );
    const sources = Array.from(
      new Set(events.map((e) => e.source).filter((x): x is string => Boolean(x)))
    );
    return { actors, targets, ips, sources };
  }, [data]);

  const handleTransition = async (targetStatus: AlertStatus) => {
    if (!canOperate || !data) return;
    setUpdatingStatus(true);
    try {
      const updated = await apiClient.updateAlertStatus(alertId, {
        status: targetStatus,
        resolutionNotes: resolutionNotes.trim() || undefined,
      });
      onAlertUpdated(updated);
      await loadInvestigation();
    } catch (err) {
      onErrorNotice(
        err instanceof Error ? err.message : "Failed to transition alert status."
      );
    } finally {
      setUpdatingStatus(false);
    }
  };

  const handleAddNote = async (e: FormEvent) => {
    e.preventDefault();
    if (!canOperate || !noteInput.trim()) return;
    setSavingNote(true);
    try {
      await apiClient.addAlertNote(alertId, { content: noteInput.trim() });
      setNoteInput("");
      onSuccessNotice("Investigation note recorded.");
      await loadInvestigation();
    } catch (err) {
      onErrorNotice(
        err instanceof Error ? err.message : "Failed to record investigation note."
      );
    } finally {
      setSavingNote(false);
    }
  };

  const toggleEventExpanded = (eventId: string) => {
    setExpandedEventIds((prev) => ({
      ...prev,
      [eventId]: !prev[eventId],
    }));
  };

  if (loading && !data) {
    return (
      <div className="py-16 text-center text-xs font-mono text-[#A88EAF]">
        <Loader2 className="h-4 w-4 animate-spin inline mr-2" />
        Loading alert investigation workspace...
      </div>
    );
  }

  if (error && !data) {
    return (
      <div className="space-y-4">
        <Button variant="secondary" size="sm" onClick={onBack}>
          <ArrowLeft className="h-3.5 w-3.5" />
          Back to Alerts
        </Button>
        <div className="border border-[#C47C82]/40 bg-[#C47C82]/8 px-4 py-3 text-xs text-[#E9E1E8]">
          {error}
        </div>
      </div>
    );
  }

  if (!data) return null;

  const { alert, rule, correlatedEvents, notes, history, recommendedAction } = data;
  const transitions = ALLOWED_TRANSITIONS[alert.status];

  return (
    <div className="eh-fade-in space-y-8">
      {/* Header Ribbon */}
      <div className="border-b border-[#2D2132] pb-6 flex flex-wrap items-start justify-between gap-4">
        <div className="space-y-3 min-w-0">
          <div className="flex flex-wrap items-center gap-3">
            <Button variant="secondary" size="xs" onClick={onBack}>
              <ArrowLeft className="h-3 w-3" />
              All Alerts
            </Button>
            <span className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
              Incident {formatShortId(alert.id)} · Triggered {formatRelativeTime(alert.createdAt)}
            </span>
          </div>

          <div className="flex flex-wrap items-center gap-2.5">
            <Badge variant={getAlertSeverityTone(alert.severity)} dot>
              {alert.severity}
            </Badge>
            <Badge variant={getAlertStatusTone(alert.status)}>{alert.status}</Badge>
            <span className="font-mono text-[11px] text-[#D8C8DC]">
              Rule: {rule.name}
            </span>
          </div>

          <h2 className="font-serif text-[28px] sm:text-[34px] leading-tight text-[#E9E1E8]">
            {alert.title}
          </h2>
          <p className="text-sm text-[#A88EAF] max-w-3xl leading-relaxed">
            {alert.description}
          </p>
        </div>

        <div className="border border-[#332437] bg-[#18131E] px-4 py-3 font-mono text-[11px] space-y-1.5 min-w-[230px]">
          <div className="flex justify-between gap-4">
            <span className="text-[#A88EAF]">Occurred</span>
            <span className="text-[#E9E1E8]">{formatTimestamp(alert.occurredAt)}</span>
          </div>
          <div className="flex justify-between gap-4">
            <span className="text-[#A88EAF]">Created</span>
            <span className="text-[#E9E1E8]">{formatTimestamp(alert.createdAt)}</span>
          </div>
          <div className="flex justify-between gap-4">
            <span className="text-[#A88EAF]">Acknowledged</span>
            <span className="text-[#E9E1E8]">
              {alert.acknowledgedAt ? formatTimestamp(alert.acknowledgedAt) : "—"}
            </span>
          </div>
          <div className="flex justify-between gap-4">
            <span className="text-[#A88EAF]">Resolved</span>
            <span className="text-[#E9E1E8]">
              {alert.resolvedAt ? formatTimestamp(alert.resolvedAt) : "—"}
            </span>
          </div>
        </div>
      </div>

      {/* Attribution & Rule Context Strip */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6">
        <section className="lg:col-span-5 border border-[#332437] bg-[#18131E] p-5 space-y-4">
          <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
            Subject &amp; Entity Attribution
          </div>
          <div className="grid grid-cols-2 gap-4 text-xs">
            <div>
              <div className="font-mono text-[10px] uppercase text-[#A88EAF]">Actors</div>
              <div className="mt-1 font-mono text-[#E9E1E8] break-all">
                {attribution.actors.length > 0 ? attribution.actors.join(", ") : "—"}
              </div>
            </div>
            <div>
              <div className="font-mono text-[10px] uppercase text-[#A88EAF]">Targets</div>
              <div className="mt-1 font-mono text-[#E9E1E8] break-all">
                {attribution.targets.length > 0 ? attribution.targets.join(", ") : "—"}
              </div>
            </div>
            <div>
              <div className="font-mono text-[10px] uppercase text-[#A88EAF]">
                Source IPs
              </div>
              <div className="mt-1 font-mono text-[#E9E1E8] break-all">
                {attribution.ips.length > 0 ? attribution.ips.join(", ") : "—"}
              </div>
            </div>
            <div>
              <div className="font-mono text-[10px] uppercase text-[#A88EAF]">
                Telemetry Sources
              </div>
              <div className="mt-1 font-mono text-[#E9E1E8] break-all">
                {attribution.sources.length > 0 ? attribution.sources.join(", ") : "—"}
              </div>
            </div>
          </div>

          <div className="border-t border-[#281E2E] pt-3 space-y-1">
            <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#D6A66F]">
              Recommended Analyst Action
            </div>
            <p className="text-xs text-[#E9E1E8] leading-relaxed">{recommendedAction}</p>
          </div>
        </section>

        <section className="lg:col-span-7 border border-[#332437] bg-[#18131E] p-5 space-y-4">
          <div className="flex items-center justify-between">
            <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
              Triggering Detection Rule
            </div>
            <Badge variant={rule.isEnabled ? "lavender" : "muted"} dot>
              {rule.isEnabled ? "Enabled" : "Disabled"}
            </Badge>
          </div>

          <div className="space-y-1">
            <div className="font-serif text-[20px] text-[#E9E1E8]">{rule.name}</div>
            <p className="text-xs text-[#A88EAF]">{rule.description}</p>
          </div>

          <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 border-t border-[#281E2E] pt-3 font-mono text-[11px]">
            <div>
              <div className="text-[10px] text-[#A88EAF]">Condition</div>
              <div className="mt-0.5 text-[#E9E1E8]">{rule.conditionType}</div>
            </div>
            <div>
              <div className="text-[10px] text-[#A88EAF]">Event Pattern</div>
              <div className="mt-0.5 text-[#D8C8DC] truncate">{rule.eventTypePattern}</div>
            </div>
            <div>
              <div className="text-[10px] text-[#A88EAF]">Threshold / Window</div>
              <div className="mt-0.5 text-[#E9E1E8]">
                {rule.thresholdCount} in {rule.windowSeconds}s
              </div>
            </div>
            <div>
              <div className="text-[10px] text-[#A88EAF]">Cooldown</div>
              <div className="mt-0.5 text-[#E9E1E8]">{rule.cooldownSeconds}s</div>
            </div>
          </div>
        </section>
      </div>

      {/* Main Split: Correlated Events Timeline vs Response, Notes & History */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-8 items-start">
        {/* Correlated Event Timeline & Inline Payloads */}
        <section className="lg:col-span-7 space-y-4">
          <div className="flex items-center justify-between border-b border-[#2D2132] pb-2.5">
            <div>
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Correlated Telemetry Timeline
              </div>
              <h3 className="mt-0.5 font-serif text-[22px] text-[#E9E1E8]">
                Evidence Events ({correlatedEvents.length})
              </h3>
            </div>
          </div>

          {correlatedEvents.length === 0 ? (
            <div className="border border-dashed border-[#332437] p-8 text-center text-xs text-[#A88EAF]">
              No correlated events attached to this alert.
            </div>
          ) : (
            <div className="divide-y divide-[#281E2E] border border-[#332437] bg-[#18131E]">
              {correlatedEvents.map((ev) => {
                const isExpanded = Boolean(expandedEventIds[ev.id]);
                const isTrigger = ev.id === alert.triggeringEventId;
                return (
                  <div key={ev.id} className="p-4 space-y-3">
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div className="space-y-1 min-w-0">
                        <div className="flex flex-wrap items-center gap-2">
                          <span className="font-mono text-xs font-medium text-[#E9E1E8]">
                            {ev.eventType}
                          </span>
                          <Badge variant={getEventSeverityTone(ev.severity)}>
                            {ev.severity}
                          </Badge>
                          <Badge variant={getProcessingStatusTone(ev.processingStatus)}>
                            {ev.processingStatus}
                          </Badge>
                          {isTrigger && <Badge variant="amber">Triggering Event</Badge>}
                        </div>
                        <div className="font-mono text-[10px] text-[#A88EAF]">
                          {formatTimestamp(ev.occurredAt)} · Source: {ev.source} · Actor:{" "}
                          {ev.actor ?? "—"} · Target: {ev.target ?? "—"} · IP:{" "}
                          {ev.ipAddress ?? "—"}
                        </div>
                      </div>

                      <div className="flex items-center gap-2">
                        <Button
                          variant="secondary"
                          size="xs"
                          onClick={() => toggleEventExpanded(ev.id)}
                        >
                          {isExpanded ? (
                            <ChevronDown className="h-3 w-3" />
                          ) : (
                            <ChevronRight className="h-3 w-3" />
                          )}
                          Payload
                        </Button>
                        <Button
                          variant="ghost"
                          size="xs"
                          onClick={() => onInspectEvent(ev.id)}
                        >
                          Drawer
                        </Button>
                      </div>
                    </div>

                    {isExpanded && (
                      <div className="space-y-3 border-t border-[#281E2E] pt-3">
                        <pre className="overflow-x-auto border border-[#2D2132] bg-[#120E16] p-3 font-mono text-[11px] text-[#D8C8DC] leading-relaxed">
                          {formatJsonPretty(ev.payloadJson)}
                        </pre>
                        {ev.attempts.length > 0 && (
                          <div className="space-y-1.5">
                            <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                              Worker Attempts
                            </div>
                            <div className="space-y-1">
                              {ev.attempts.map((att) => (
                                <div
                                  key={att.id}
                                  className="flex flex-wrap items-center justify-between gap-2 text-[11px] font-mono bg-[#141018] border border-[#281E2E] px-2.5 py-1.5"
                                >
                                  <span className="text-[#E9E1E8]">
                                    Attempt #{att.attemptNumber} · {att.workerInstance}
                                  </span>
                                  <div className="flex items-center gap-2">
                                    <span className="text-[#A88EAF]">
                                      {formatDurationMs(att.durationMs)}
                                    </span>
                                    <Badge variant={getAttemptOutcomeTone(att.outcome)}>
                                      {att.outcome}
                                    </Badge>
                                  </div>
                                </div>
                              ))}
                            </div>
                          </div>
                        )}
                      </div>
                    )}
                  </div>
                );
              })}
            </div>
          )}
        </section>

        {/* Right Rail: Status Lifecycle, Investigation Notes, History */}
        <aside className="lg:col-span-5 space-y-6">
          {/* Lifecycle Transition Panel */}
          <section className="border border-[#332437] bg-[#18131E] p-5 space-y-4">
            <div className="flex items-center justify-between">
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Incident Response &amp; Resolution
              </div>
              <ShieldCheck className="h-4 w-4 text-[#A88EAF]" />
            </div>

            {canOperate ? (
              <>
                <div className="space-y-1.5">
                  <label className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                    Resolution / Triage Summary
                  </label>
                  <Textarea
                    value={resolutionNotes}
                    onChange={(e) => setResolutionNotes(e.target.value)}
                    placeholder="Document containment actions, root cause, or false-positive rationale..."
                    disabled={updatingStatus}
                  />
                </div>

                <div className="flex flex-wrap gap-2">
                  {transitions.map((t) => (
                    <Button
                      key={t.target}
                      variant={
                        t.target === "Resolved"
                          ? "default"
                          : t.target === "Dismissed"
                            ? "destructive"
                            : "secondary"
                      }
                      size="sm"
                      disabled={updatingStatus}
                      onClick={() => void handleTransition(t.target)}
                    >
                      {updatingStatus && <Loader2 className="h-3 w-3 animate-spin" />}
                      {t.label}
                    </Button>
                  ))}
                </div>
              </>
            ) : (
              <div className="space-y-2 text-xs text-[#A88EAF]">
                <p>Viewer role is read-only. Status transitions are disabled.</p>
                {alert.resolutionNotes && (
                  <div className="border border-[#2D2132] bg-[#141018] p-3 text-[#E9E1E8]">
                    {alert.resolutionNotes}
                  </div>
                )}
              </div>
            )}
          </section>

          {/* Investigation Notes */}
          <section className="border border-[#332437] bg-[#18131E] p-5 space-y-4">
            <div className="flex items-center justify-between">
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Investigation Notes ({notes.length})
              </div>
              <MessageSquarePlus className="h-4 w-4 text-[#A88EAF]" />
            </div>

            {canOperate && (
              <form onSubmit={handleAddNote} className="space-y-2.5">
                <Textarea
                  value={noteInput}
                  onChange={(e) => setNoteInput(e.target.value)}
                  placeholder="Add an analyst investigation observation..."
                  disabled={savingNote}
                />
                <div className="flex justify-end">
                  <Button
                    type="submit"
                    size="sm"
                    disabled={savingNote || !noteInput.trim()}
                  >
                    {savingNote ? "Saving..." : "Record Note"}
                  </Button>
                </div>
              </form>
            )}

            {notes.length === 0 ? (
              <div className="text-xs text-[#A88EAF] border-t border-[#281E2E] pt-3">
                No investigation notes recorded yet.
              </div>
            ) : (
              <div className="divide-y divide-[#281E2E] border-t border-[#281E2E] pt-2">
                {notes.map((note) => (
                  <div key={note.id} className="py-3 space-y-1">
                    <div className="flex items-center justify-between font-mono text-[10px] text-[#A88EAF]">
                      <span className="text-[#D8C8DC]">{note.authorUsername}</span>
                      <span>{formatTimestamp(note.createdAt)}</span>
                    </div>
                    <p className="text-xs text-[#E9E1E8] whitespace-pre-wrap leading-relaxed">
                      {note.content}
                    </p>
                  </div>
                ))}
              </div>
            )}
          </section>

          {/* Lifecycle Audit History */}
          <section className="border border-[#332437] bg-[#18131E] p-5 space-y-4">
            <div className="flex items-center justify-between">
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Lifecycle History ({history.length})
              </div>
              <Clock className="h-4 w-4 text-[#A88EAF]" />
            </div>

            {history.length === 0 ? (
              <div className="text-xs text-[#A88EAF]">No history entries recorded.</div>
            ) : (
              <div className="space-y-3 border-l border-[#332437] pl-3.5">
                {history.map((entry) => (
                  <div key={entry.id} className="space-y-0.5 text-xs">
                    <div className="flex items-center justify-between gap-2 font-mono text-[10px]">
                      <span className="text-[#D8C8DC]">{entry.action}</span>
                      <span className="text-[#A88EAF]/80">
                        {formatRelativeTime(entry.createdAt)}
                      </span>
                    </div>
                    {(entry.fromStatus || entry.toStatus) && (
                      <div className="font-mono text-[11px] text-[#E9E1E8]">
                        {entry.fromStatus ?? "—"} → {entry.toStatus ?? "—"}
                      </div>
                    )}
                    {entry.details && (
                      <p className="text-[11px] text-[#A88EAF] leading-relaxed">
                        {entry.details}
                      </p>
                    )}
                    <div className="font-mono text-[10px] text-[#A88EAF]/70">
                      by {entry.actorUsername} · {formatTimestamp(entry.createdAt)}
                    </div>
                  </div>
                ))}
              </div>
            )}
          </section>
        </aside>
      </div>
    </div>
  );
}
