import { useCallback, useEffect, useRef, useState } from "react";
import {
  ArrowUpRight,
  CheckCircle2,
  Loader2,
  Play,
  RefreshCw,
  ShieldAlert,
} from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/form-controls";
import { apiClient } from "@/lib/api";
import {
  formatRelativeTime,
  formatShortId,
  getAlertSeverityTone,
  getAlertStatusTone,
  getEventSeverityTone,
  getProcessingStatusTone,
} from "@/lib/formatters";
import type {
  ScenarioDefinitionDto,
  ScenarioRunResponse,
  ScenarioRunStatusDto,
  UserRole,
} from "@/types/api";

interface ScenariosViewProps {
  userRole: UserRole;
  refreshToken: number;
  onInspectEvent: (eventId: string) => void;
  onInvestigateAlert: (alertId: string) => void;
  onSuccessNotice: (message: string) => void;
  onErrorNotice: (message: string) => void;
  onScenarioCompleted: () => void;
}

interface ScenarioOverride {
  actor: string;
  target: string;
  ipAddress: string;
}

export function ScenariosView({
  userRole,
  refreshToken,
  onInspectEvent,
  onInvestigateAlert,
  onSuccessNotice,
  onErrorNotice,
  onScenarioCompleted,
}: ScenariosViewProps) {
  const canExecute = userRole === "Admin" || userRole === "SecurityAnalyst";

  const [scenarios, setScenarios] = useState<ScenarioDefinitionDto[]>([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [overrides, setOverrides] = useState<Record<string, ScenarioOverride>>({});
  const [runningKey, setRunningKey] = useState<string | null>(null);

  const [activeRun, setActiveRun] = useState<ScenarioRunResponse | null>(null);
  const [runStatus, setRunStatus] = useState<ScenarioRunStatusDto | null>(null);
  const [isPolling, setIsPolling] = useState(false);
  const pollTimerRef = useRef<number | null>(null);
  const pollCountRef = useRef(0);

  const clearPollTimer = useCallback(() => {
    if (pollTimerRef.current !== null) {
      window.clearTimeout(pollTimerRef.current);
      pollTimerRef.current = null;
    }
  }, []);

  useEffect(() => clearPollTimer, [clearPollTimer]);

  const loadScenarios = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const list = await apiClient.listScenarios();
      setScenarios(list);
      setOverrides((prev) => {
        const next = { ...prev };
        for (const item of list) {
          if (!next[item.key]) {
            next[item.key] = {
              actor: item.defaultActor,
              target: item.defaultTarget,
              ipAddress: "",
            };
          }
        }
        return next;
      });
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load security scenarios.");
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadScenarios();
  }, [loadScenarios, refreshToken]);

  const pollCorrelationStatus = useCallback(
    async (correlationId: string) => {
      try {
        const status = await apiClient.getScenarioRunStatus(correlationId);
        setRunStatus(status);

        const doneProcessing = status.isCompleted;
        pollCountRef.current += 1;

        if (doneProcessing || pollCountRef.current >= 30) {
          setIsPolling(false);
          onScenarioCompleted();
          return;
        }

        pollTimerRef.current = window.setTimeout(() => {
          void pollCorrelationStatus(correlationId);
        }, 1000);
      } catch (err) {
        setIsPolling(false);
        onErrorNotice(
          err instanceof Error ? err.message : "Failed to poll scenario execution status."
        );
      }
    },
    [onErrorNotice, onScenarioCompleted]
  );

  const handleRunScenario = async (scenario: ScenarioDefinitionDto) => {
    if (!canExecute || runningKey) return;

    clearPollTimer();
    setRunningKey(scenario.key);
    pollCountRef.current = 0;

    const current = overrides[scenario.key];
    try {
      const response = await apiClient.runScenario(scenario.key, {
        actor: current?.actor?.trim() || undefined,
        target: current?.target?.trim() || undefined,
        ipAddress: current?.ipAddress?.trim() || undefined,
      });
      setActiveRun(response);
      setRunStatus(null);
      setIsPolling(true);
      onSuccessNotice(
        `Scenario "${scenario.name}" queued ${response.generatedEventCount} event(s) for background worker evaluation.`
      );
      void pollCorrelationStatus(response.correlationId);
    } catch (err) {
      onErrorNotice(err instanceof Error ? err.message : "Failed to execute scenario.");
    } finally {
      setRunningKey(null);
    }
  };

  const handleOverrideChange = (
    key: string,
    field: keyof ScenarioOverride,
    value: string
  ) => {
    setOverrides((prev) => ({
      ...prev,
      [key]: {
        actor: prev[key]?.actor ?? "",
        target: prev[key]?.target ?? "",
        ipAddress: prev[key]?.ipAddress ?? "",
        [field]: value,
      },
    }));
  };

  return (
    <div className="eh-fade-in space-y-8">
      <div className="border-y border-[#2D2132] bg-[#18131E] px-4 py-3.5 flex flex-wrap items-center justify-between gap-3">
        <div>
          <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
            End-to-End Pipeline Verification
          </div>
          <p className="mt-1 text-xs text-[#E9E1E8]">
            Scenarios submit real security events through{" "}
            <code className="font-mono text-[#D8C8DC]">EventService</code>, allowing the
            background Worker Service and Detection Engine to correlate and persist alerts.
          </p>
        </div>

        {!canExecute && (
          <Badge variant="muted" dot>
            Viewer Role · Execution Disabled
          </Badge>
        )}
      </div>

      {error && (
        <div className="border border-[#C47C82]/40 bg-[#C47C82]/8 px-4 py-3 text-xs text-[#E9E1E8]">
          {error}
        </div>
      )}

      {loading && scenarios.length === 0 ? (
        <div className="py-12 text-center text-xs text-[#A88EAF] font-mono">
          Loading scenario library...
        </div>
      ) : (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          {scenarios.map((scenario) => {
            const ov = overrides[scenario.key] ?? {
              actor: scenario.defaultActor,
              target: scenario.defaultTarget,
              ipAddress: "",
            };
            const isRunningThis = runningKey === scenario.key;

            return (
              <section
                key={scenario.key}
                className="border border-[#332437] bg-[#18131E] p-5 flex flex-col justify-between gap-5"
              >
                <div className="space-y-3">
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                        {scenario.category} · {scenario.eventCount} Event
                        {scenario.eventCount === 1 ? "" : "s"}
                      </div>
                      <h3 className="mt-1 font-serif text-[22px] leading-tight text-[#E9E1E8]">
                        {scenario.name}
                      </h3>
                    </div>
                    <Badge variant={getAlertSeverityTone(scenario.expectedSeverity)} dot>
                      {scenario.expectedSeverity}
                    </Badge>
                  </div>

                  <p className="text-xs text-[#A88EAF] leading-relaxed">
                    {scenario.description}
                  </p>

                  <div className="border-t border-[#261C2B] pt-3 flex items-center justify-between text-[11px]">
                    <span className="font-mono text-[#A88EAF]">Expected Rule</span>
                    <span className="font-mono text-[#D8C8DC]">
                      {scenario.expectedRuleName}
                    </span>
                  </div>
                </div>

                <div className="space-y-3 border-t border-[#261C2B] pt-4">
                  <div className="grid grid-cols-1 sm:grid-cols-3 gap-2.5">
                    <div>
                      <label className="block font-mono text-[9px] uppercase tracking-[0.14em] text-[#A88EAF] mb-1">
                        Actor
                      </label>
                      <Input
                        value={ov.actor}
                        onChange={(e) =>
                          handleOverrideChange(scenario.key, "actor", e.target.value)
                        }
                        disabled={!canExecute || Boolean(runningKey)}
                        placeholder={scenario.defaultActor}
                      />
                    </div>
                    <div>
                      <label className="block font-mono text-[9px] uppercase tracking-[0.14em] text-[#A88EAF] mb-1">
                        Target
                      </label>
                      <Input
                        value={ov.target}
                        onChange={(e) =>
                          handleOverrideChange(scenario.key, "target", e.target.value)
                        }
                        disabled={!canExecute || Boolean(runningKey)}
                        placeholder={scenario.defaultTarget}
                      />
                    </div>
                    <div>
                      <label className="block font-mono text-[9px] uppercase tracking-[0.14em] text-[#A88EAF] mb-1">
                        Source IP (opt.)
                      </label>
                      <Input
                        value={ov.ipAddress}
                        onChange={(e) =>
                          handleOverrideChange(scenario.key, "ipAddress", e.target.value)
                        }
                        disabled={!canExecute || Boolean(runningKey)}
                        placeholder="Auto"
                      />
                    </div>
                  </div>

                  <div className="flex items-center justify-between pt-1">
                    <span className="font-mono text-[10px] text-[#A88EAF]/80">
                      Key: {scenario.key}
                    </span>
                    <Button
                      size="sm"
                      disabled={!canExecute || Boolean(runningKey)}
                      onClick={() => handleRunScenario(scenario)}
                    >
                      {isRunningThis ? (
                        <>
                          <Loader2 className="h-3.5 w-3.5 animate-spin" />
                          Dispatching...
                        </>
                      ) : (
                        <>
                          <Play className="h-3 w-3" />
                          Run Scenario
                        </>
                      )}
                    </Button>
                  </div>
                </div>
              </section>
            );
          })}
        </div>
      )}

      {activeRun && (
        <section className="border border-[#39283D] bg-[#1A1420] p-6 space-y-6">
          <div className="flex flex-wrap items-start justify-between gap-4 border-b border-[#2D2132] pb-4">
            <div>
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Live Execution Telemetry · Correlation{" "}
                <span className="text-[#D8C8DC]">{activeRun.correlationId}</span>
              </div>
              <h3 className="mt-1 font-serif text-[24px] text-[#E9E1E8]">
                {activeRun.scenarioName}
              </h3>
            </div>

            <div className="flex items-center gap-2.5">
              {isPolling ? (
                <Badge variant="amber" dot>
                  Worker Processing
                </Badge>
              ) : runStatus?.isCompleted ? (
                <Badge variant="lavender" dot>
                  Evaluation Complete
                </Badge>
              ) : (
                <Badge variant="muted" dot>
                  Dispatched
                </Badge>
              )}
              <Button
                variant="secondary"
                size="xs"
                onClick={() => void pollCorrelationStatus(activeRun.correlationId)}
              >
                <RefreshCw className="h-3 w-3" />
                Refresh Run
              </Button>
            </div>
          </div>

          <div className="grid grid-cols-2 sm:grid-cols-5 gap-4">
            <div className="border border-[#2D2132] bg-[#141018] p-3">
              <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Generated
              </div>
              <div className="mt-1 font-serif text-[26px] text-[#E9E1E8]">
                {runStatus?.totalEvents ?? activeRun.generatedEventCount}
              </div>
            </div>
            <div className="border border-[#2D2132] bg-[#141018] p-3">
              <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Pending
              </div>
              <div className="mt-1 font-serif text-[26px] text-[#D6A66F]">
                {runStatus?.pendingEvents ?? activeRun.generatedEventCount}
              </div>
            </div>
            <div className="border border-[#2D2132] bg-[#141018] p-3">
              <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Processed
              </div>
              <div className="mt-1 font-serif text-[26px] text-[#D8C8DC]">
                {runStatus?.processedEvents ?? 0}
              </div>
            </div>
            <div className="border border-[#2D2132] bg-[#141018] p-3">
              <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Failed / DLQ
              </div>
              <div className="mt-1 font-serif text-[26px] text-[#C47C82]">
                {(runStatus?.failedEvents ?? 0) + (runStatus?.deadLetteredEvents ?? 0)}
              </div>
            </div>
            <div className="border border-[#2D2132] bg-[#141018] p-3">
              <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Alerts Triggered
              </div>
              <div className="mt-1 font-serif text-[26px] text-[#C47C82]">
                {runStatus?.alerts.length ?? 0}
              </div>
            </div>
          </div>

          <div className="grid grid-cols-1 lg:grid-cols-12 gap-6">
            <div className="lg:col-span-6 space-y-3">
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Generated Alerts ({runStatus?.alerts.length ?? 0})
              </div>
              {runStatus && runStatus.alerts.length > 0 ? (
                <div className="divide-y divide-[#281E2E] border border-[#2D2132] bg-[#141018]">
                  {runStatus.alerts.map((alert) => (
                    <div
                      key={alert.id}
                      className="p-3.5 flex items-start justify-between gap-3"
                    >
                      <div className="min-w-0 space-y-1">
                        <div className="flex flex-wrap items-center gap-2">
                          <Badge variant={getAlertSeverityTone(alert.severity)} dot>
                            {alert.severity}
                          </Badge>
                          <Badge variant={getAlertStatusTone(alert.status)}>
                            {alert.status}
                          </Badge>
                          <span className="font-mono text-[10px] text-[#A88EAF]">
                            {alert.correlatedEventCount} correlated
                          </span>
                        </div>
                        <div className="text-sm font-medium text-[#E9E1E8]">
                          {alert.title}
                        </div>
                        <div className="font-mono text-[10px] text-[#A88EAF]">
                          Rule: {alert.ruleName} · {formatRelativeTime(alert.createdAt)}
                        </div>
                      </div>
                      <Button
                        size="xs"
                        onClick={() => onInvestigateAlert(alert.id)}
                      >
                        Investigate
                        <ArrowUpRight className="h-3 w-3" />
                      </Button>
                    </div>
                  ))}
                </div>
              ) : (
                <div className="border border-dashed border-[#332437] p-5 text-xs text-[#A88EAF] flex items-center gap-2.5">
                  {isPolling ? (
                    <>
                      <Loader2 className="h-4 w-4 animate-spin text-[#D6A66F]" />
                      <span>
                        Waiting for Worker Service to evaluate events against detection rules...
                      </span>
                    </>
                  ) : runStatus?.isCompleted ? (
                    <>
                      <ShieldAlert className="h-4 w-4 text-[#A88EAF]" />
                      <span>
                        Events completed processing without generating a new alert (check if
                        the rule is disabled or within its cooldown window).
                      </span>
                    </>
                  ) : (
                    <>
                      <CheckCircle2 className="h-4 w-4 text-[#A88EAF]" />
                      <span>No alerts correlated yet.</span>
                    </>
                  )}
                </div>
              )}
            </div>

            <div className="lg:col-span-6 space-y-3">
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Correlated Events ({runStatus?.events.length ?? activeRun.generatedEventCount})
              </div>
              <div className="divide-y divide-[#281E2E] border border-[#2D2132] bg-[#141018] max-h-72 overflow-y-auto">
                {(runStatus?.events ?? []).map((ev) => (
                  <button
                    key={ev.id}
                    type="button"
                    onClick={() => onInspectEvent(ev.id)}
                    className="w-full text-left px-3.5 py-2.5 hover:bg-[#1E1724] flex items-center justify-between gap-3 cursor-pointer"
                  >
                    <div className="min-w-0">
                      <div className="flex items-center gap-2">
                        <span className="font-mono text-xs text-[#E9E1E8] truncate">
                          {ev.eventType}
                        </span>
                        <Badge variant={getEventSeverityTone(ev.severity)}>
                          {ev.severity}
                        </Badge>
                      </div>
                      <div className="mt-0.5 font-mono text-[10px] text-[#A88EAF] truncate">
                        {formatShortId(ev.id)} · {ev.actor ?? "—"} → {ev.target ?? "—"}
                      </div>
                    </div>
                    <Badge variant={getProcessingStatusTone(ev.processingStatus)}>
                      {ev.processingStatus}
                    </Badge>
                  </button>
                ))}
                {(!runStatus || runStatus.events.length === 0) && (
                  <div className="p-4 text-xs text-[#A88EAF]">
                    Waiting for telemetry snapshot...
                  </div>
                )}
              </div>
            </div>
          </div>
        </section>
      )}
    </div>
  );
}
