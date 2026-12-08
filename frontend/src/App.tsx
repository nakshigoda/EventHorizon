import { useCallback, useEffect, useState } from "react";
import { Loader2 } from "lucide-react";
import { EventDetailDrawer } from "@/components/drawers/EventDetailDrawer";
import { EventSubmitDrawer } from "@/components/drawers/EventSubmitDrawer";
import { RuleEditorDrawer } from "@/components/drawers/RuleEditorDrawer";
import {
  AppShell,
  type FeedbackNotice,
  type NavSection,
} from "@/components/layout/AppShell";
import { AdminView } from "@/components/views/AdminView";
import { AlertsView } from "@/components/views/AlertsView";
import { EventsView } from "@/components/views/EventsView";
import { InvestigationView } from "@/components/views/InvestigationView";
import { LoginView } from "@/components/views/LoginView";
import { OverviewView } from "@/components/views/OverviewView";
import { ProcessingView } from "@/components/views/ProcessingView";
import { RulesView } from "@/components/views/RulesView";
import { ScenariosView } from "@/components/views/ScenariosView";
import { apiClient, setUnauthorizedListener } from "@/lib/api";
import { formatDatabaseLabel, formatShortId } from "@/lib/formatters";
import type {
  AlertDetailDto,
  AlertSummaryDto,
  AuthUserDto,
  DashboardActivityDto,
  DashboardOverviewDto,
  DetectionRuleDto,
  EventSummaryDto,
  IngestEventResponse,
  ProcessingHealthDto,
  SystemStatusDto,
} from "@/types/api";

export function App() {
  const [authChecking, setAuthChecking] = useState(true);
  const [currentUser, setCurrentUser] = useState<AuthUserDto | null>(null);

  const [section, setSection] = useState<NavSection>("overview");
  const [investigatingAlertId, setInvestigatingAlertId] = useState<string | null>(null);
  const [isRefreshing, setIsRefreshing] = useState(false);
  const [autoPoll, setAutoPoll] = useState(false);
  const [refreshToken, setRefreshToken] = useState(0);

  const [systemStatus, setSystemStatus] = useState<SystemStatusDto | null>(null);
  const [apiReachable, setApiReachable] = useState(false);
  const [overview, setOverview] = useState<DashboardOverviewDto | null>(null);
  const [health, setHealth] = useState<ProcessingHealthDto | null>(null);
  const [activity, setActivity] = useState<DashboardActivityDto | null>(null);
  const [recentEvents, setRecentEvents] = useState<EventSummaryDto[]>([]);
  const [recentAlerts, setRecentAlerts] = useState<AlertSummaryDto[]>([]);
  const [rules, setRules] = useState<DetectionRuleDto[]>([]);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [notice, setNotice] = useState<FeedbackNotice | null>(null);

  // Interactive drawers
  const [ingestDrawerOpen, setIngestDrawerOpen] = useState(false);
  const [selectedEventId, setSelectedEventId] = useState<string | null>(null);
  const [ruleDrawerOpen, setRuleDrawerOpen] = useState(false);
  const [editingRule, setEditingRule] = useState<DetectionRuleDto | null>(null);

  useEffect(() => {
    setUnauthorizedListener(() => {
      setCurrentUser(null);
      setInvestigatingAlertId(null);
      setSection("overview");
    });
    return () => setUnauthorizedListener(null);
  }, []);

  useEffect(() => {
    let active = true;
    const bootstrap = async () => {
      try {
        const status = await apiClient.getSystemStatus();
        if (active) {
          setSystemStatus(status);
          setApiReachable(true);
        }
      } catch {
        if (active) {
          setApiReachable(false);
        }
      }

      try {
        const me = await apiClient.getMe();
        if (active) {
          setCurrentUser(me);
        }
      } catch {
        if (active) {
          setCurrentUser(null);
        }
      } finally {
        if (active) {
          setAuthChecking(false);
        }
      }
    };
    void bootstrap();
    return () => {
      active = false;
    };
  }, []);

  const loadData = useCallback(async () => {
    if (!currentUser) return;

    setIsRefreshing(true);
    setErrorMessage(null);

    let status: SystemStatusDto;
    try {
      status = await apiClient.getSystemStatus();
      setSystemStatus(status);
      setApiReachable(true);
    } catch (err) {
      setApiReachable(false);
      setSystemStatus(null);
      setOverview(null);
      setHealth(null);
      setActivity(null);
      setRecentEvents([]);
      setRecentAlerts([]);
      setRules([]);
      setErrorMessage(
        err instanceof Error ? err.message : "Failed to reach EventHorizon backend API"
      );
      setIsRefreshing(false);
      return;
    }

    if (!status.databaseConnected) {
      const dbLabel = formatDatabaseLabel(status.databaseProvider);
      setErrorMessage(
        `API is online, but ${dbLabel} database is not yet connected or migrated`
      );
      setOverview(null);
      setHealth(null);
      setActivity(null);
      setRecentEvents([]);
      setRecentAlerts([]);
      setRules([]);
      setIsRefreshing(false);
      return;
    }

    const [overviewRes, healthRes, activityRes, eventsRes, alertsRes, rulesRes] =
      await Promise.allSettled([
        apiClient.getDashboardOverview(),
        apiClient.getProcessingHealth(),
        apiClient.getDashboardActivity(),
        apiClient.listEvents({ page: 1, pageSize: 15 }),
        apiClient.listAlerts({ page: 1, pageSize: 20 }),
        apiClient.listRules(),
      ]);

    const failures: string[] = [];

    if (overviewRes.status === "fulfilled") {
      setOverview(overviewRes.value);
    } else {
      setOverview(null);
      failures.push(
        `overview (${overviewRes.reason instanceof Error ? overviewRes.reason.message : "failed"})`
      );
    }

    if (healthRes.status === "fulfilled") {
      setHealth(healthRes.value);
    } else {
      setHealth(null);
      failures.push(
        `processing-health (${healthRes.reason instanceof Error ? healthRes.reason.message : "failed"})`
      );
    }

    if (activityRes.status === "fulfilled") {
      setActivity(activityRes.value);
    } else {
      setActivity(null);
      failures.push(
        `activity (${activityRes.reason instanceof Error ? activityRes.reason.message : "failed"})`
      );
    }

    if (eventsRes.status === "fulfilled") {
      setRecentEvents(eventsRes.value.items);
    } else {
      setRecentEvents([]);
      failures.push(
        `events (${eventsRes.reason instanceof Error ? eventsRes.reason.message : "failed"})`
      );
    }

    if (alertsRes.status === "fulfilled") {
      setRecentAlerts(alertsRes.value.items);
    } else {
      setRecentAlerts([]);
      failures.push(
        `alerts (${alertsRes.reason instanceof Error ? alertsRes.reason.message : "failed"})`
      );
    }

    if (rulesRes.status === "fulfilled") {
      setRules(rulesRes.value);
    } else {
      setRules([]);
      failures.push(
        `rules (${rulesRes.reason instanceof Error ? rulesRes.reason.message : "failed"})`
      );
    }

    if (failures.length > 0) {
      setErrorMessage(`Some dashboard endpoints failed: ${failures.join("; ")}`);
    }

    setRefreshToken((t) => t + 1);
    setIsRefreshing(false);
  }, [currentUser]);

  useEffect(() => {
    if (currentUser) {
      void loadData();
    }
  }, [currentUser, loadData]);

  useEffect(() => {
    if (!autoPoll || !currentUser) return;
    const timer = window.setInterval(() => {
      void loadData();
    }, 5000);
    return () => window.clearInterval(timer);
  }, [autoPoll, currentUser, loadData]);

  const showSuccess = (message: string) => setNotice({ type: "success", message });
  const showError = (message: string) => setNotice({ type: "error", message });

  const handleSelectSection = (next: NavSection) => {
    if (next === "admin" && currentUser?.role !== "Admin") {
      return;
    }
    setInvestigatingAlertId(null);
    setSection(next);
  };

  const handleOpenInvestigation = (alertId: string) => {
    setSection("alerts");
    setInvestigatingAlertId(alertId);
  };

  const handleLogout = async () => {
    try {
      await apiClient.logout();
    } catch {
      // Clear local session state regardless
    }
    setCurrentUser(null);
    setInvestigatingAlertId(null);
    setSection("overview");
    setNotice(null);
  };

  const handleEventSubmitted = (response: IngestEventResponse, eventType: string) => {
    showSuccess(
      `Event '${eventType}' (${formatShortId(response.id)}…) accepted with status ${response.processingStatus}.`
    );
    void loadData();
  };

  const handleEventRetried = (eventId: string) => {
    showSuccess(`Event ${formatShortId(eventId)}… requeued for worker processing.`);
    void loadData();
  };

  const handleAlertUpdated = (alert: AlertDetailDto) => {
    showSuccess(`Alert '${alert.title}' updated to ${alert.status}.`);
    void loadData();
  };

  const handleRuleSaved = (rule: DetectionRuleDto, isNew: boolean) => {
    showSuccess(
      isNew
        ? `Detection rule '${rule.name}' created.`
        : `Detection rule '${rule.name}' updated.`
    );
    void loadData();
  };

  const handleRuleToggled = (rule: DetectionRuleDto) => {
    showSuccess(
      `Rule '${rule.name}' ${rule.isEnabled ? "enabled" : "disabled"}.`
    );
    void loadData();
  };

  if (authChecking) {
    return (
      <div className="min-h-screen bg-[#141018] text-[#A88EAF] flex items-center justify-center gap-2.5 font-mono text-xs">
        <Loader2 className="h-4 w-4 animate-spin" />
        Verifying session...
      </div>
    );
  }

  if (!currentUser) {
    return (
      <LoginView
        systemStatus={systemStatus}
        apiReachable={apiReachable}
        onAuthenticated={(user) => {
          setCurrentUser(user);
          setSection("overview");
          setInvestigatingAlertId(null);
          setNotice(null);
        }}
      />
    );
  }

  const canOperate =
    currentUser.role === "Admin" || currentUser.role === "SecurityAnalyst";
  const canManageRules = currentUser.role === "Admin";

  return (
    <>
      <AppShell
        currentUser={currentUser}
        onLogout={() => void handleLogout()}
        activeSection={section}
        onSelectSection={handleSelectSection}
        systemStatus={systemStatus}
        overview={overview}
        apiReachable={apiReachable}
        isRefreshing={isRefreshing}
        autoPoll={autoPoll}
        onToggleAutoPoll={() => setAutoPoll((prev) => !prev)}
        onRefresh={() => void loadData()}
        onOpenIngestDrawer={() => canOperate && setIngestDrawerOpen(true)}
        notice={notice}
        onDismissNotice={() => setNotice(null)}
      >
        {section === "overview" && (
          <OverviewView
            overview={overview}
            health={health}
            activity={activity}
            systemStatus={systemStatus}
            recentEvents={recentEvents}
            recentAlerts={recentAlerts}
            rules={rules}
            userRole={currentUser.role}
            isLoading={isRefreshing}
            errorMessage={errorMessage}
            onNavigate={handleSelectSection}
            onInspectEvent={setSelectedEventId}
            onInspectAlert={handleOpenInvestigation}
          />
        )}

        {section === "events" && (
          <EventsView
            userRole={currentUser.role}
            refreshToken={refreshToken}
            onInspectEvent={setSelectedEventId}
            onOpenSubmitDrawer={() => canOperate && setIngestDrawerOpen(true)}
            onRetrySuccess={handleEventRetried}
            onErrorNotice={showError}
          />
        )}

        {section === "alerts" &&
          (investigatingAlertId ? (
            <InvestigationView
              alertId={investigatingAlertId}
              userRole={currentUser.role}
              refreshToken={refreshToken}
              onBack={() => setInvestigatingAlertId(null)}
              onInspectEvent={setSelectedEventId}
              onAlertUpdated={handleAlertUpdated}
              onSuccessNotice={showSuccess}
              onErrorNotice={showError}
            />
          ) : (
            <AlertsView
              userRole={currentUser.role}
              refreshToken={refreshToken}
              onInspectAlert={handleOpenInvestigation}
              onAlertUpdated={handleAlertUpdated}
              onErrorNotice={showError}
            />
          ))}

        {section === "rules" && (
          <RulesView
            userRole={currentUser.role}
            rules={rules}
            isLoading={isRefreshing}
            errorMessage={errorMessage}
            onCreateRule={() => {
              if (!canManageRules) return;
              setEditingRule(null);
              setRuleDrawerOpen(true);
            }}
            onEditRule={(rule) => {
              if (!canManageRules) return;
              setEditingRule(rule);
              setRuleDrawerOpen(true);
            }}
            onRuleToggled={handleRuleToggled}
            onErrorNotice={showError}
          />
        )}

        {section === "processing" && (
          <ProcessingView
            userRole={currentUser.role}
            health={health}
            refreshToken={refreshToken}
            errorMessage={errorMessage}
            onInspectEvent={setSelectedEventId}
            onRetrySuccess={handleEventRetried}
            onErrorNotice={showError}
          />
        )}

        {section === "scenarios" && (
          <ScenariosView
            userRole={currentUser.role}
            refreshToken={refreshToken}
            onInspectEvent={setSelectedEventId}
            onInvestigateAlert={handleOpenInvestigation}
            onSuccessNotice={showSuccess}
            onErrorNotice={showError}
            onScenarioCompleted={() => void loadData()}
          />
        )}

        {section === "admin" && currentUser.role === "Admin" && (
          <AdminView
            currentUser={currentUser}
            refreshToken={refreshToken}
            onSuccessNotice={showSuccess}
            onErrorNotice={showError}
          />
        )}
      </AppShell>

      {canOperate && (
        <EventSubmitDrawer
          open={ingestDrawerOpen}
          onClose={() => setIngestDrawerOpen(false)}
          onSubmitted={handleEventSubmitted}
        />
      )}

      <EventDetailDrawer
        userRole={currentUser.role}
        eventId={selectedEventId}
        onClose={() => setSelectedEventId(null)}
        onRetried={handleEventRetried}
      />

      {canManageRules && (
        <RuleEditorDrawer
          open={ruleDrawerOpen}
          editingRule={editingRule}
          onClose={() => setRuleDrawerOpen(false)}
          onSaved={handleRuleSaved}
        />
      )}
    </>
  );
}
