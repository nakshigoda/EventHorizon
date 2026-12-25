import { useState, type ReactNode } from "react";
import {
  CheckCircle2,
  LogOut,
  Menu,
  Plus,
  Radio,
  RefreshCw,
  AlertTriangle,
  X,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import { formatDatabaseLabel } from "@/lib/formatters";
import { cn } from "@/lib/utils";
import type { AuthUserDto, DashboardOverviewDto, SystemStatusDto } from "@/types/api";

export type NavSection =
  | "overview"
  | "events"
  | "alerts"
  | "rules"
  | "processing"
  | "scenarios"
  | "admin";

export interface FeedbackNotice {
  type: "success" | "error";
  message: string;
}

interface AppShellProps {
  currentUser: AuthUserDto;
  onLogout: () => void;
  activeSection: NavSection;
  onSelectSection: (section: NavSection) => void;
  systemStatus: SystemStatusDto | null;
  overview: DashboardOverviewDto | null;
  apiReachable: boolean;
  isRefreshing: boolean;
  autoPoll: boolean;
  onToggleAutoPoll: () => void;
  onRefresh: () => void;
  onOpenIngestDrawer: () => void;
  notice: FeedbackNotice | null;
  onDismissNotice: () => void;
  children: ReactNode;
}

const NAV_ITEMS: {
  id: NavSection;
  index: string;
  label: string;
  eyebrow: string;
  caption: string;
  adminOnly?: boolean;
}[] = [
  {
    id: "overview",
    index: "01",
    label: "Overview",
    eyebrow: "01 // Operational Posture",
    caption: "System telemetry, alert lifecycle, and processing posture",
  },
  {
    id: "events",
    index: "02",
    label: "Event Stream",
    eyebrow: "02 // Ingested Telemetry",
    caption: "Filter, inspect payloads, and trace processing attempts",
  },
  {
    id: "alerts",
    index: "03",
    label: "Security Alerts",
    eyebrow: "03 // Incident Investigation",
    caption: "Correlated detections, investigation notes, and lifecycle closure",
  },
  {
    id: "rules",
    index: "04",
    label: "Detection Rules",
    eyebrow: "04 // Rule Evaluators",
    caption: "Threshold, severity, and field-pattern policy definitions",
  },
  {
    id: "processing",
    index: "05",
    label: "Processing History",
    eyebrow: "05 // Worker & Queue",
    caption: "Execution latency, exponential backoff retries, and dead-letter queue",
  },
  {
    id: "scenarios",
    index: "06",
    label: "Scenario Simulator",
    eyebrow: "06 // Threat Simulation",
    caption: "Run end-to-end attack telemetry scenarios through worker & rules",
  },
  {
    id: "admin",
    index: "07",
    label: "Administration",
    eyebrow: "07 // Governance & Runtime",
    caption: "Operator accounts, RBAC role assignments, and worker configuration",
    adminOnly: true,
  },
];

function HorizonMark() {
  return (
    <svg
      width="26"
      height="26"
      viewBox="0 0 26 26"
      fill="none"
      aria-hidden="true"
      className="shrink-0"
    >
      <circle cx="13" cy="13" r="10.5" stroke="#39283D" strokeWidth="1" />
      <path
        d="M5.5 13A7.5 7.5 0 0 1 20.5 13"
        stroke="#D8C8DC"
        strokeWidth="1.25"
        strokeLinecap="square"
      />
      <line x1="2.5" y1="15.5" x2="23.5" y2="15.5" stroke="#A88EAF" strokeWidth="1" />
      <circle cx="13" cy="15.5" r="1.75" fill="#D6A66F" />
    </svg>
  );
}

export function AppShell({
  currentUser,
  onLogout,
  activeSection,
  onSelectSection,
  systemStatus,
  overview,
  apiReachable,
  isRefreshing,
  autoPoll,
  onToggleAutoPoll,
  onRefresh,
  onOpenIngestDrawer,
  notice,
  onDismissNotice,
  children,
}: AppShellProps) {
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);

  const visibleNavItems = NAV_ITEMS.filter(
    (item) => !item.adminOnly || currentUser.role === "Admin"
  );
  const canIngestEvents =
    currentUser.role === "Admin" || currentUser.role === "SecurityAnalyst";
  const currentMeta =
    visibleNavItems.find((item) => item.id === activeSection) ?? visibleNavItems[0];
  const dbLabel = formatDatabaseLabel(systemStatus?.databaseProvider);
  const issueQueueCount = (overview?.failedEvents ?? 0) + (overview?.deadLetteredEvents ?? 0);

  const renderSidebarContent = () => (
    <div className="flex h-full flex-col justify-between overflow-y-auto bg-[#17121B] text-[#E9E1E8]">
      <div>
        {/* Brand Colophon */}
        <div className="border-b border-[#2D2132] px-5 py-6">
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-3">
              <HorizonMark />
              <div>
                <h1 className="font-serif text-[22px] font-normal leading-none tracking-[-0.02em] text-[#E9E1E8]">
                  EventHorizon
                </h1>
                <div className="mt-1.5 flex items-center gap-2 font-mono text-[9.5px] uppercase tracking-[0.18em] text-[#A88EAF]">
                  <span>SecOps</span>
                  <span className="text-[#39283D]">/</span>
                  <span>Observatory</span>
                </div>
              </div>
            </div>
            <button
              type="button"
              onClick={() => setMobileMenuOpen(false)}
              className="lg:hidden flex h-7 w-7 items-center justify-center border border-[#39283D] text-[#A88EAF] hover:text-[#E9E1E8]"
              aria-label="Close navigation"
            >
              <X className="h-3.5 w-3.5" />
            </button>
          </div>
        </div>

        {/* Navigation Ledger */}
        <div className="px-5 pt-6 pb-2.5">
          <span className="font-mono text-[9.5px] uppercase tracking-[0.18em] text-[#A88EAF]/70">
            Console Sections
          </span>
        </div>

        <nav className="px-3 space-y-0.5" aria-label="Primary navigation">
          {visibleNavItems.map((item) => {
            const isActive = item.id === activeSection;

            let counter: number | null = null;
            let counterTone = "text-[#A88EAF]";
            if (item.id === "alerts" && (overview?.openAlerts ?? 0) > 0) {
              counter = overview!.openAlerts;
              counterTone = "text-[#C47C82]";
            } else if (item.id === "processing" && issueQueueCount > 0) {
              counter = issueQueueCount;
              counterTone = "text-[#D6A66F]";
            }

            return (
              <button
                key={item.id}
                type="button"
                onClick={() => {
                  onSelectSection(item.id);
                  setMobileMenuOpen(false);
                }}
                className={cn(
                  "group relative w-full text-left px-3 py-2.5 flex items-center justify-between gap-2 transition-all duration-150 cursor-pointer border-l-2",
                  isActive
                    ? "border-[#D8C8DC] bg-[#241B29] text-[#E9E1E8]"
                    : "border-transparent text-[#A88EAF] hover:bg-[#1E1724] hover:text-[#E9E1E8]"
                )}
              >
                <div className="flex items-baseline gap-3 min-w-0">
                  <span
                    className={cn(
                      "font-mono text-[10px] tabular-nums transition-colors",
                      isActive ? "text-[#D6A66F]" : "text-[#A88EAF]/55 group-hover:text-[#A88EAF]"
                    )}
                  >
                    {item.index}
                  </span>
                  <span className="text-[13px] font-medium tracking-[0.01em] truncate">
                    {item.label}
                  </span>
                </div>
                {counter !== null && (
                  <span className={cn("font-mono text-[11px] tabular-nums shrink-0", counterTone)}>
                    {counter}
                  </span>
                )}
              </button>
            );
          })}
        </nav>
      </div>

      {/* Integrated Infrastructure Readout */}
      <div className="border-t border-[#2D2132] bg-[#141018] px-5 py-4 space-y-3">
        <div className="font-mono text-[9.5px] uppercase tracking-[0.18em] text-[#A88EAF]/70">
          Runtime Topology
        </div>

        <div className="space-y-2 text-[11px]">
          <div className="flex items-center justify-between">
            <span className="text-[#A88EAF]">Web API</span>
            <span className="inline-flex items-center gap-1.5 font-mono text-[10px] uppercase tracking-[0.08em]">
              <span
                className={cn(
                  "h-1.5 w-1.5 rotate-45",
                  apiReachable ? "bg-[#D8C8DC]" : "bg-[#C47C82]"
                )}
              />
              <span className={apiReachable ? "text-[#E9E1E8]" : "text-[#C47C82]"}>
                {apiReachable ? "Online" : "Offline"}
              </span>
            </span>
          </div>

          <div className="flex items-center justify-between">
            <span className="text-[#A88EAF]">{dbLabel}</span>
            <span className="inline-flex items-center gap-1.5 font-mono text-[10px] uppercase tracking-[0.08em]">
              <span
                className={cn(
                  "h-1.5 w-1.5 rotate-45",
                  systemStatus?.databaseConnected ? "bg-[#D8C8DC]" : "bg-[#D6A66F]"
                )}
              />
              <span
                className={
                  systemStatus?.databaseConnected ? "text-[#D8C8DC]" : "text-[#D6A66F]"
                }
              >
                {systemStatus?.databaseConnected
                  ? "Connected"
                  : apiReachable
                    ? "Disconnected"
                    : "Unknown"}
              </span>
            </span>
          </div>
        </div>

        <div
          className="border-t border-[#291E2D] pt-2.5 font-mono text-[10px] text-[#A88EAF]/65 truncate"
          title={systemStatus?.databaseProvider}
        >
          {systemStatus?.databaseProvider ?? "Awaiting provider status"}
        </div>

        <div className="border-t border-[#2D2132] pt-3 flex items-center justify-between gap-2">
          <div className="min-w-0">
            <div className="text-xs font-medium text-[#E9E1E8] truncate">
              {currentUser.displayName}
            </div>
            <div className="font-mono text-[10px] text-[#A88EAF] truncate">
              {currentUser.username} · {currentUser.role}
            </div>
          </div>
          <Button
            variant="ghost"
            size="icon"
            onClick={onLogout}
            title="Sign out"
            aria-label="Sign out"
          >
            <LogOut className="h-3.5 w-3.5" />
          </Button>
        </div>
      </div>
    </div>
  );

  return (
    <div className="min-h-screen bg-[#141018] text-[#E9E1E8] flex">
      <aside className="hidden lg:block w-60 shrink-0 border-r border-[#2D2132] sticky top-0 h-screen">
        {renderSidebarContent()}
      </aside>

      {mobileMenuOpen && (
        <div
          className="fixed inset-0 z-50 lg:hidden flex bg-[#0E0B11]/85 backdrop-blur-[2px]"
          onClick={() => setMobileMenuOpen(false)}
        >
          <aside
            className="w-60 h-full border-r border-[#39283D]"
            onClick={(e) => e.stopPropagation()}
          >
            {renderSidebarContent()}
          </aside>
        </div>
      )}

      <div className="flex-1 min-w-0 flex flex-col">
        {/* Editorial Masthead */}
        <header className="sticky top-0 z-30 border-b border-[#2D2132] bg-[#141018]/95 backdrop-blur-sm">
          <div className="flex flex-wrap items-end justify-between gap-4 px-5 sm:px-8 lg:px-10 py-4">
            <div className="flex items-start gap-3 min-w-0">
              <button
                type="button"
                onClick={() => setMobileMenuOpen(true)}
                className="lg:hidden mt-1 flex h-8 w-8 items-center justify-center border border-[#39283D] bg-[#1B1521] text-[#D8C8DC] hover:border-[#A88EAF]/60"
                aria-label="Open navigation"
              >
                <Menu className="h-4 w-4" />
              </button>
              <div className="min-w-0">
                <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                  {currentMeta.eyebrow}
                </div>
                <div className="mt-1 flex flex-wrap items-baseline gap-x-4 gap-y-1">
                  <h2 className="font-serif text-[28px] font-normal leading-none tracking-[-0.02em] text-[#E9E1E8]">
                    {currentMeta.label}
                  </h2>
                  <span className="hidden md:inline text-xs text-[#A88EAF]/85">
                    {currentMeta.caption}
                  </span>
                </div>
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              {systemStatus?.timestampUtc && (
                <span className="hidden xl:inline font-mono text-[10px] tracking-[0.06em] text-[#A88EAF]/80 pr-2">
                  SYNC {new Date(systemStatus.timestampUtc).toLocaleTimeString()}
                </span>
              )}

              <Button
                variant={autoPoll ? "amber" : "secondary"}
                size="sm"
                onClick={onToggleAutoPoll}
                title="Automatically refresh telemetry every 5 seconds"
              >
                <Radio className={cn("h-3 w-3", autoPoll && "animate-pulse")} />
                {autoPoll ? "Live · 5s" : "Manual"}
              </Button>

              <Button
                variant="secondary"
                size="sm"
                onClick={onRefresh}
                disabled={isRefreshing}
              >
                <RefreshCw className={cn("h-3 w-3", isRefreshing && "animate-spin")} />
                Refresh
              </Button>

              {canIngestEvents && (
                <Button variant="default" size="sm" onClick={onOpenIngestDrawer}>
                  <Plus className="h-3.5 w-3.5" />
                  Submit Event
                </Button>
              )}

              <Button
                variant="secondary"
                size="sm"
                onClick={onLogout}
                title={`Signed in as ${currentUser.username} (${currentUser.role}) — Sign out to switch roles`}
              >
                <LogOut className="h-3.5 w-3.5" />
                <span className="hidden sm:inline">
                  {currentUser.username} · Switch User
                </span>
                <span className="sm:hidden">Sign Out</span>
              </Button>
            </div>
          </div>

          {notice && (
            <div
              className={cn(
                "eh-fade-in border-t px-5 sm:px-8 lg:px-10 py-2.5 flex items-center justify-between gap-4 text-xs",
                notice.type === "success"
                  ? "border-[#39283D] bg-[#1B1521] text-[#D8C8DC]"
                  : "border-[#C47C82]/40 bg-[#C47C82]/10 text-[#C47C82]"
              )}
            >
              <div className="flex items-center gap-2.5 min-w-0">
                {notice.type === "success" ? (
                  <CheckCircle2 className="h-3.5 w-3.5 shrink-0 text-[#D8C8DC]" />
                ) : (
                  <AlertTriangle className="h-3.5 w-3.5 shrink-0 text-[#C47C82]" />
                )}
                <span className="truncate">{notice.message}</span>
              </div>
              <button
                type="button"
                onClick={onDismissNotice}
                className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF] hover:text-[#E9E1E8] shrink-0 cursor-pointer"
              >
                Dismiss
              </button>
            </div>
          )}
        </header>

        <main className="flex-1 px-5 sm:px-8 lg:px-10 py-7 max-w-[1440px] w-full mx-auto">
          {children}
        </main>
      </div>
    </div>
  );
}
