import { ArrowRight, Play } from "lucide-react";
import { EventTimeline } from "@/components/telemetry/EventTimeline";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  formatDatabaseLabel,
  formatDurationMs,
  formatRelativeTime,
  getAlertSeverityTone,
  getAlertStatusTone,
  getAttemptOutcomeTone,
} from "@/lib/formatters";
import type {
  AlertSeverity,
  AlertSummaryDto,
  DashboardActivityDto,
  DashboardOverviewDto,
  DetectionRuleDto,
  EventSummaryDto,
  ProcessingHealthDto,
  SystemStatusDto,
  UserRole,
} from "@/types/api";

interface OverviewViewProps {
  overview: DashboardOverviewDto | null;
  health: ProcessingHealthDto | null;
  activity: DashboardActivityDto | null;
  systemStatus: SystemStatusDto | null;
  recentEvents: EventSummaryDto[];
  recentAlerts: AlertSummaryDto[];
  rules: DetectionRuleDto[];
  userRole: UserRole;
  isLoading: boolean;
  errorMessage: string | null;
  onNavigate: (section: "events" | "alerts" | "rules" | "processing" | "scenarios") => void;
  onInspectEvent: (eventId: string) => void;
  onInspectAlert: (alertId: string) => void;
}

function PipelineEfficiencyArc({
  processedPct,
  hasFailures,
}: {
  processedPct: number | null;
  hasFailures: boolean;
}) {
  const radius = 38;
  const circumference = 2 * Math.PI * radius;
  const pct = processedPct ?? 0;
  const strokeDashoffset = circumference - (pct / 100) * circumference;

  return (
    <svg width="96" height="96" viewBox="0 0 96 96" className="shrink-0" aria-hidden="true">
      <circle
        cx="48"
        cy="48"
        r={radius}
        fill="none"
        stroke="#2B1F30"
        strokeWidth="3"
      />
      {processedPct !== null && (
        <circle
          cx="48"
          cy="48"
          r={radius}
          fill="none"
          stroke={hasFailures ? "#D6A66F" : "#D8C8DC"}
          strokeWidth="3"
          strokeDasharray={circumference}
          strokeDashoffset={strokeDashoffset}
          strokeLinecap="butt"
          transform="rotate(-90 48 48)"
          className="transition-all duration-500"
        />
      )}
      <text
        x="48"
        y="46"
        textAnchor="middle"
        className="fill-[#E9E1E8] font-serif text-[20px]"
      >
        {processedPct !== null ? `${processedPct}%` : "—"}
      </text>
      <text
        x="48"
        y="60"
        textAnchor="middle"
        className="fill-[#A88EAF] font-mono text-[8px] uppercase tracking-[0.14em]"
      >
        Cleared
      </text>
    </svg>
  );
}

export function OverviewView({
  overview,
  health,
  activity,
  systemStatus,
  recentEvents,
  recentAlerts,
  rules,
  userRole,
  isLoading,
  errorMessage,
  onNavigate,
  onInspectEvent,
  onInspectAlert,
}: OverviewViewProps) {
  const fmt = (value: number | undefined) =>
    value === undefined ? "—" : value.toLocaleString();

  const totalEvents = overview?.totalEvents ?? 0;
  const processedPct =
    totalEvents > 0 && overview
      ? Math.round((overview.processedEvents / totalEvents) * 100)
      : null;

  const pipelineSegments = [
    {
      label: "Processed",
      value: health?.processedCount ?? 0,
      color: "bg-[#D8C8DC]",
      textTone: "text-[#E9E1E8]",
    },
    {
      label: "Pending",
      value: health?.pendingCount ?? 0,
      color: "bg-[#D6A66F]",
      textTone: "text-[#D6A66F]",
    },
    {
      label: "Processing",
      value: health?.processingCount ?? 0,
      color: "bg-[#A88EAF]",
      textTone: "text-[#D8C8DC]",
    },
    {
      label: "Failed",
      value: health?.failedCount ?? 0,
      color: "bg-[#C47C82]/75",
      textTone: "text-[#C47C82]",
    },
    {
      label: "Dead-Lettered",
      value: health?.deadLetteredCount ?? 0,
      color: "bg-[#C47C82]",
      textTone: "text-[#C47C82]",
    },
  ];

  const healthTotal = pipelineSegments.reduce((sum, s) => sum + s.value, 0);

  const severityCounts: Record<AlertSeverity, number> = activity
    ? {
        Critical: activity.activeAlertSeverity.critical,
        High: activity.activeAlertSeverity.high,
        Medium: activity.activeAlertSeverity.medium,
        Low: activity.activeAlertSeverity.low,
      }
    : {
        Critical: 0,
        High: 0,
        Medium: 0,
        Low: 0,
      };
  if (!activity) {
    for (const alert of recentAlerts) {
      severityCounts[alert.severity] += 1;
    }
  }
  const maxSeverityCount = Math.max(1, ...Object.values(severityCounts));
  const dbLabel = formatDatabaseLabel(systemStatus?.databaseProvider);

  const lifecycleEntries = activity
    ? [
        { label: "Open", value: activity.alertLifecycle.open, tone: "text-[#C47C82]" },
        { label: "Acknowledged", value: activity.alertLifecycle.acknowledged, tone: "text-[#D6A66F]" },
        { label: "Investigating", value: activity.alertLifecycle.investigating, tone: "text-[#D8C8DC]" },
        { label: "Resolved", value: activity.alertLifecycle.resolved, tone: "text-[#E9E1E8]" },
        { label: "Dismissed", value: activity.alertLifecycle.dismissed, tone: "text-[#A88EAF]" },
      ]
    : [];

  return (
    <div className="eh-fade-in space-y-8">
      {errorMessage && (
        <div className="border-l-2 border-[#C47C82] bg-[#1B1521] px-5 py-3.5 flex flex-wrap items-center justify-between gap-4">
          <div className="space-y-0.5">
            <div className="font-mono text-[10px] font-medium uppercase tracking-[0.14em] text-[#C47C82]">
              Telemetry Degradation
            </div>
            <p className="text-xs text-[#A88EAF]">{errorMessage}</p>
          </div>
          <Badge variant="rose" dot>
            Attention
          </Badge>
        </div>
      )}

      {/* Top Asymmetric Operational Masthead */}
      <section
        aria-label="Operational posture metrics"
        className="grid grid-cols-1 xl:grid-cols-12 border-y border-[#2D2132] bg-[#17121B]/65 xl:divide-x xl:divide-[#2D2132]"
      >
        <div className="xl:col-span-8 grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 divide-y sm:divide-y-0 sm:divide-x divide-[#2D2132]">
          <div className="px-5 py-5 space-y-2">
            <div className="flex items-center justify-between font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              <span>01 · Ingested</span>
              <span className="text-[#A88EAF]/70">{dbLabel}</span>
            </div>
            <div className="font-serif text-[34px] leading-none tracking-[-0.03em] text-[#E9E1E8] tabular-nums">
              {isLoading && !overview ? "…" : fmt(overview?.totalEvents)}
            </div>
            <div className="text-[11px] text-[#A88EAF]">
              Total persisted telemetry
            </div>
          </div>

          <div className="px-5 py-5 space-y-2">
            <div className="flex items-center justify-between font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              <span>02 · Queue</span>
              {overview && overview.failedEvents + overview.deadLetteredEvents > 0 && (
                <span className="text-[#C47C82]">
                  {overview.failedEvents + overview.deadLetteredEvents} fault
                </span>
              )}
            </div>
            <div className="font-serif text-[34px] leading-none tracking-[-0.03em] text-[#D6A66F] tabular-nums">
              {isLoading && !overview
                ? "…"
                : overview
                  ? (overview.pendingEvents + overview.processingEvents).toLocaleString()
                  : "—"}
            </div>
            <div className="text-[11px] text-[#A88EAF]">
              Pending {fmt(overview?.pendingEvents)} · Active {fmt(overview?.processingEvents)}
            </div>
          </div>

          <div className="px-5 py-5 space-y-2">
            <div className="flex items-center justify-between font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              <span>03 · Alerts</span>
              {overview && overview.criticalAlerts > 0 && (
                <span className="text-[#C47C82]">{overview.criticalAlerts} crit</span>
              )}
            </div>
            <div className="font-serif text-[34px] leading-none tracking-[-0.03em] text-[#C47C82] tabular-nums">
              {isLoading && !overview ? "…" : fmt(overview?.openAlerts)}
            </div>
            <div className="text-[11px] text-[#A88EAF]">
              Requiring triage or closure
            </div>
          </div>

          <div className="px-5 py-5 space-y-2">
            <div className="flex items-center justify-between font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              <span>04 · Rules</span>
              <span className="text-[#A88EAF]/70">{rules.length} total</span>
            </div>
            <div className="font-serif text-[34px] leading-none tracking-[-0.03em] text-[#D8C8DC] tabular-nums">
              {isLoading && !overview ? "…" : fmt(overview?.enabledRules)}
            </div>
            <div className="text-[11px] text-[#A88EAF]">
              Enabled detection policies
            </div>
          </div>
        </div>

        {/* Integrated SVG Worker Efficiency Readout */}
        <div className="xl:col-span-4 border-t xl:border-t-0 border-[#2D2132] px-6 py-4 flex items-center gap-5 bg-[#19131E]/75">
          <PipelineEfficiencyArc
            processedPct={processedPct}
            hasFailures={(health?.failedCount ?? 0) + (health?.deadLetteredCount ?? 0) > 0}
          />
          <div className="min-w-0 flex-1 space-y-2.5 text-xs">
            <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              Worker Execution Profile
            </div>
            <div className="grid grid-cols-2 gap-x-4 gap-y-2">
              <div>
                <div className="text-[10px] text-[#A88EAF]">Attempts</div>
                <div className="font-mono text-sm text-[#E9E1E8] tabular-nums">
                  {fmt(health?.totalAttempts)}
                </div>
              </div>
              <div>
                <div className="text-[10px] text-[#A88EAF]">Mean Latency</div>
                <div className="font-mono text-sm text-[#E9E1E8] tabular-nums">
                  {formatDurationMs(health?.averageDurationMs)}
                </div>
              </div>
              <div className="col-span-2">
                <div className="text-[10px] text-[#A88EAF]">
                  Last Run{" "}
                  <span className="font-mono text-[#D8C8DC] ml-1">
                    {formatRelativeTime(health?.lastProcessedAt)}
                  </span>
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* Main Editorial Split — Hairline Divided, Zero Box Clutter */}
      <section className="grid grid-cols-1 lg:grid-cols-12 lg:divide-x lg:divide-[#2D2132] gap-8 lg:gap-0">
        {/* Left: Signature Event Timeline */}
        <div className="lg:col-span-7 lg:pr-8 space-y-4">
          <div className="flex items-end justify-between border-b border-[#2D2132] pb-3.5">
            <div>
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Chronological Feed
              </div>
              <h3 className="mt-1 font-serif text-2xl tracking-[-0.015em] text-[#E9E1E8]">
                Live Event Timeline
              </h3>
            </div>
            <button
              type="button"
              onClick={() => onNavigate("events")}
              className="inline-flex items-center gap-1.5 font-mono text-[11px] uppercase tracking-[0.08em] text-[#D8C8DC] hover:text-[#E9E1E8] cursor-pointer pb-0.5"
            >
              Full stream
              <ArrowRight className="h-3.5 w-3.5" />
            </button>
          </div>

          <EventTimeline
            events={recentEvents.slice(0, 8)}
            onSelectEvent={onInspectEvent}
          />
        </div>

        {/* Right: Purposeful Visualizations & Active Incidents */}
        <div className="lg:col-span-5 lg:pl-8 space-y-8">
          {/* Pipeline Breakdown */}
          <div className="space-y-4">
            <div className="flex items-end justify-between border-b border-[#2D2132] pb-3.5">
              <div>
                <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                  Throughput Telemetry
                </div>
                <h3 className="mt-1 font-serif text-2xl tracking-[-0.015em] text-[#E9E1E8]">
                  Pipeline Distribution
                </h3>
              </div>
              <button
                type="button"
                onClick={() => onNavigate("processing")}
                className="font-mono text-[11px] uppercase tracking-[0.08em] text-[#A88EAF] hover:text-[#E9E1E8] cursor-pointer pb-0.5"
              >
                Queue →
              </button>
            </div>

            <div className="h-2 w-full bg-[#1C1621] flex overflow-hidden">
              {healthTotal > 0 ? (
                pipelineSegments.map((seg) => {
                  if (seg.value === 0) return null;
                  return (
                    <div
                      key={seg.label}
                      style={{ width: `${(seg.value / healthTotal) * 100}%` }}
                      className={`${seg.color} transition-all duration-300`}
                      title={`${seg.label}: ${seg.value}`}
                    />
                  );
                })
              ) : (
                <div className="w-full bg-[#2B1F30]/60" />
              )}
            </div>

            <div className="divide-y divide-[#251B29]">
              {pipelineSegments.map((seg) => {
                const pct =
                  healthTotal > 0 ? ((seg.value / healthTotal) * 100).toFixed(0) : "0";
                return (
                  <div
                    key={seg.label}
                    className="py-2 flex items-center justify-between text-xs"
                  >
                    <div className="flex items-center gap-2.5">
                      <span className={`h-1.5 w-1.5 ${seg.color}`} />
                      <span className="text-[#A88EAF]">{seg.label}</span>
                    </div>
                    <div className="font-mono tabular-nums flex items-center gap-4">
                      <span className="text-[11px] text-[#A88EAF]/70">{pct}%</span>
                      <span className={`w-10 text-right ${seg.textTone}`}>
                        {seg.value.toLocaleString()}
                      </span>
                    </div>
                  </div>
                );
              })}
            </div>
          </div>

          {/* Alert Severity Profile + Recent Incidents */}
          <div className="space-y-4">
            <div className="flex items-end justify-between border-b border-[#2D2132] pb-3.5">
              <div>
                <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                  Incident Spectrum
                </div>
                <h3 className="mt-1 font-serif text-2xl tracking-[-0.015em] text-[#E9E1E8]">
                  Alert Severity
                </h3>
              </div>
              <button
                type="button"
                onClick={() => onNavigate("alerts")}
                className="font-mono text-[11px] uppercase tracking-[0.08em] text-[#A88EAF] hover:text-[#E9E1E8] cursor-pointer pb-0.5"
              >
                Triage →
              </button>
            </div>

            <div className="space-y-2.5">
              {(["Critical", "High", "Medium", "Low"] as AlertSeverity[]).map((sev) => {
                const count = severityCounts[sev];
                const barWidth = (count / maxSeverityCount) * 100;
                const barColor =
                  sev === "Critical" || sev === "High"
                    ? "bg-[#C47C82]"
                    : sev === "Medium"
                      ? "bg-[#D6A66F]"
                      : "bg-[#A88EAF]";

                return (
                  <div key={sev} className="grid grid-cols-12 items-center gap-3 text-[11px]">
                    <span className="col-span-3 font-mono uppercase tracking-[0.08em] text-[#A88EAF]">
                      {sev}
                    </span>
                    <div className="col-span-7 h-1.5 bg-[#1C1621]">
                      <div
                        className={`h-full transition-all duration-300 ${barColor}`}
                        style={{ width: `${count > 0 ? Math.max(4, barWidth) : 0}%` }}
                      />
                    </div>
                    <span className="col-span-2 text-right font-mono text-[#E9E1E8] tabular-nums">
                      {count}
                    </span>
                  </div>
                );
              })}
            </div>

            <div className="pt-2 space-y-2">
              <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Latest Security Alerts
              </div>
              {recentAlerts.length === 0 ? (
                <div className="border-t border-b border-dashed border-[#332437] py-5 text-xs text-[#A88EAF]">
                  No security alerts raised.
                </div>
              ) : (
                <div className="divide-y divide-[#251B29] border-t border-b border-[#2D2132]">
                  {recentAlerts.slice(0, 4).map((alert) => {
                    const accent =
                      alert.severity === "Critical" || alert.severity === "High"
                        ? "border-l-[#C47C82]"
                        : alert.severity === "Medium"
                          ? "border-l-[#D6A66F]"
                          : "border-l-[#A88EAF]";
                    return (
                      <button
                        key={alert.id}
                        type="button"
                        onClick={() => onInspectAlert(alert.id)}
                        className={`w-full text-left border-l-2 ${accent} pl-3.5 pr-2 py-2.5 hover:bg-[#1E1724] transition-colors cursor-pointer space-y-1`}
                      >
                        <div className="flex items-center justify-between gap-2">
                          <span className="text-xs font-medium text-[#E9E1E8] truncate">
                            {alert.title}
                          </span>
                          <Badge appearance="inline" variant={getAlertSeverityTone(alert.severity)}>
                            {alert.severity}
                          </Badge>
                        </div>
                        <div className="flex items-center justify-between text-[11px] text-[#A88EAF]">
                          <span className="truncate">{alert.ruleName}</span>
                          <Badge appearance="inline" variant={getAlertStatusTone(alert.status)} dot>
                            {alert.status}
                          </Badge>
                        </div>
                      </button>
                    );
                  })}
                </div>
              )}
            </div>
          </div>
        </div>
      </section>

      {/* Alert Lifecycle, Recent Attempts, Investigation Activity & Scenario Simulator Entry */}
      <section className="grid grid-cols-1 lg:grid-cols-12 gap-6 border-t border-[#2D2132] pt-8">
        <div className="lg:col-span-4 border border-[#332437] bg-[#18131E] p-5 space-y-4">
          <div className="flex items-center justify-between border-b border-[#281E2E] pb-3">
            <div>
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Incident Posture
              </div>
              <h3 className="mt-1 font-serif text-[20px] text-[#E9E1E8]">
                Alert Lifecycle Breakdown
              </h3>
            </div>
            <button
              type="button"
              onClick={() => onNavigate("alerts")}
              className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF] hover:text-[#E9E1E8] cursor-pointer"
            >
              Alerts →
            </button>
          </div>

          {lifecycleEntries.length > 0 ? (
            <div className="divide-y divide-[#251B29]">
              {lifecycleEntries.map((item) => (
                <div key={item.label} className="py-2 flex items-center justify-between text-xs">
                  <span className="text-[#A88EAF]">{item.label}</span>
                  <span className={`font-mono tabular-nums ${item.tone}`}>
                    {item.value.toLocaleString()}
                  </span>
                </div>
              ))}
            </div>
          ) : (
            <div className="text-xs text-[#A88EAF]">Awaiting alert telemetry...</div>
          )}

          <div className="border-t border-[#281E2E] pt-3 flex items-center justify-between gap-3">
            <div className="text-[11px] text-[#A88EAF]">
              {userRole === "Viewer"
                ? "Inspect end-to-end threat scenarios."
                : "Simulate attacks to test detection coverage."}
            </div>
            <Button
              variant="secondary"
              size="xs"
              onClick={() => onNavigate("scenarios")}
            >
              <Play className="h-3 w-3" />
              Scenarios
            </Button>
          </div>
        </div>

        <div className="lg:col-span-4 border border-[#332437] bg-[#18131E] p-5 space-y-4">
          <div className="flex items-center justify-between border-b border-[#281E2E] pb-3">
            <div>
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Worker Telemetry
              </div>
              <h3 className="mt-1 font-serif text-[20px] text-[#E9E1E8]">
                Recent Processing Attempts
              </h3>
            </div>
            <button
              type="button"
              onClick={() => onNavigate("processing")}
              className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF] hover:text-[#E9E1E8] cursor-pointer"
            >
              History →
            </button>
          </div>

          {activity && activity.recentAttempts.length > 0 ? (
            <div className="divide-y divide-[#251B29]">
              {activity.recentAttempts.slice(0, 5).map((attempt) => (
                <button
                  key={attempt.id}
                  type="button"
                  onClick={() => onInspectEvent(attempt.eventId)}
                  className="w-full text-left py-2 hover:bg-[#1E1724] px-1.5 -mx-1.5 transition-colors cursor-pointer flex items-center justify-between gap-2"
                >
                  <div className="min-w-0">
                    <div className="font-mono text-[11px] text-[#E9E1E8] truncate">
                      {attempt.eventType}
                    </div>
                    <div className="font-mono text-[10px] text-[#A88EAF]">
                      #{attempt.attemptNumber} · {formatDurationMs(attempt.durationMs)} ·{" "}
                      {formatRelativeTime(attempt.startedAt)}
                    </div>
                  </div>
                  <Badge appearance="inline" variant={getAttemptOutcomeTone(attempt.outcome)}>
                    {attempt.outcome}
                  </Badge>
                </button>
              ))}
            </div>
          ) : (
            <div className="text-xs text-[#A88EAF]">No worker attempts recorded yet.</div>
          )}
        </div>

        <div className="lg:col-span-4 border border-[#332437] bg-[#18131E] p-5 space-y-4">
          <div className="flex items-center justify-between border-b border-[#281E2E] pb-3">
            <div>
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Analyst Audit Feed
              </div>
              <h3 className="mt-1 font-serif text-[20px] text-[#E9E1E8]">
                Recent Investigation Activity
              </h3>
            </div>
          </div>

          {activity && activity.recentInvestigations.length > 0 ? (
            <div className="divide-y divide-[#251B29]">
              {activity.recentInvestigations.slice(0, 5).map((entry) => (
                <button
                  key={entry.id}
                  type="button"
                  onClick={() => onInspectAlert(entry.alertId)}
                  className="w-full text-left py-2 hover:bg-[#1E1724] px-1.5 -mx-1.5 transition-colors cursor-pointer space-y-0.5"
                >
                  <div className="flex items-center justify-between gap-2 text-[11px]">
                    <span className="font-medium text-[#E9E1E8] truncate">
                      {entry.alertTitle}
                    </span>
                    <span className="font-mono text-[10px] text-[#D6A66F] shrink-0">
                      {entry.action}
                    </span>
                  </div>
                  <div className="font-mono text-[10px] text-[#A88EAF] truncate">
                    {entry.actorUsername}
                    {entry.toStatus ? ` · → ${entry.toStatus}` : ""} ·{" "}
                    {formatRelativeTime(entry.createdAt)}
                  </div>
                </button>
              ))}
            </div>
          ) : (
            <div className="text-xs text-[#A88EAF]">No investigation updates yet.</div>
          )}
        </div>
      </section>
    </div>
  );
}
