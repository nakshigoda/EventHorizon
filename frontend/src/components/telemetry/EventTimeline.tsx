import { ArrowUpRight } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import {
  formatRelativeTime,
  getEventSeverityTone,
  getProcessingStatusTone,
} from "@/lib/formatters";
import { cn } from "@/lib/utils";
import type { EventSummaryDto } from "@/types/api";

interface EventTimelineProps {
  events: EventSummaryDto[];
  onSelectEvent: (eventId: string) => void;
  emptyTitle?: string;
  emptyDescription?: string;
}

const NODE_STYLE: Record<EventSummaryDto["severity"], string> = {
  Critical: "rotate-45 border-[#C47C82] bg-[#C47C82]",
  High: "rotate-45 border-[#C47C82] bg-[#141018]",
  Medium: "border-[#D6A66F] bg-[#D6A66F]",
  Low: "border-[#A88EAF] bg-[#141018]",
  Info: "border-[#A88EAF]/50 bg-[#141018]",
};

function formatTimeOnly(iso: string): string {
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return "—";
  return d.toLocaleTimeString(undefined, {
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
    hour12: false,
  });
}

export function EventTimeline({
  events,
  onSelectEvent,
  emptyTitle = "No telemetry events recorded yet",
  emptyDescription = "Submit a test event or send traffic to POST /api/events to observe live rule evaluation along this timeline.",
}: EventTimelineProps) {
  if (events.length === 0) {
    return (
      <div className="border-t border-b border-dashed border-[#332437] py-12 text-center">
        <div className="font-serif text-[22px] text-[#D8C8DC]">{emptyTitle}</div>
        <p className="mt-2 text-xs text-[#A88EAF] max-w-md mx-auto leading-relaxed">
          {emptyDescription}
        </p>
      </div>
    );
  }

  return (
    <div className="relative">
      {events.map((ev, index) => {
        const isLast = index === events.length - 1;
        return (
          <button
            key={ev.id}
            type="button"
            onClick={() => onSelectEvent(ev.id)}
            className={cn(
              "group relative w-full text-left flex items-stretch transition-colors duration-150 hover:bg-[#1E1724]/80 cursor-pointer",
              !isLast && "border-b border-[#251B29]"
            )}
          >
            {/* Left Time Gutter */}
            <div className="hidden sm:flex w-24 shrink-0 flex-col items-end justify-start py-4 pr-4">
              <span className="font-mono text-[11px] text-[#D8C8DC] tabular-nums">
                {formatTimeOnly(ev.occurredAt)}
              </span>
              <span className="mt-0.5 font-mono text-[10px] text-[#A88EAF]/70">
                {formatRelativeTime(ev.occurredAt)}
              </span>
            </div>

            {/* Vertical Thread & Severity Node */}
            <div className="relative w-6 shrink-0 flex justify-center">
              <span
                className={cn(
                  "w-px bg-[#332437]",
                  index === 0 ? "mt-5 h-[calc(100%-20px)]" : isLast ? "h-5" : "h-full"
                )}
                aria-hidden="true"
              />
              <span
                className={cn(
                  "absolute top-[20px] h-2 w-2 border transition-transform duration-150 group-hover:scale-125",
                  NODE_STYLE[ev.severity]
                )}
                aria-hidden="true"
              />
            </div>

            {/* Event Payload Summary */}
            <div className="min-w-0 flex-1 py-3.5 pl-2 pr-3 flex items-start justify-between gap-3">
              <div className="min-w-0 space-y-1.5">
                <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
                  <span className="font-mono text-[13px] font-medium text-[#E9E1E8] group-hover:text-[#D8C8DC] truncate">
                    {ev.eventType}
                  </span>
                  <Badge appearance="inline" variant={getEventSeverityTone(ev.severity)}>
                    {ev.severity}
                  </Badge>
                </div>

                <div className="flex flex-wrap items-center gap-x-3 gap-y-0.5 text-[11px] text-[#A88EAF]">
                  <span className="sm:hidden font-mono text-[#D8C8DC]">
                    {formatTimeOnly(ev.occurredAt)}
                  </span>
                  <span>
                    <span className="text-[#A88EAF]/65">src </span>
                    <span className="text-[#D8C8DC]">{ev.source}</span>
                  </span>
                  {ev.actor && (
                    <span>
                      <span className="text-[#A88EAF]/65">actor </span>
                      <span className="font-mono text-[#E9E1E8]">{ev.actor}</span>
                    </span>
                  )}
                  {ev.target && (
                    <span>
                      <span className="text-[#A88EAF]/65">target </span>
                      <span className="font-mono text-[#D8C8DC]">{ev.target}</span>
                    </span>
                  )}
                  {ev.ipAddress && (
                    <span className="font-mono text-[#A88EAF]">{ev.ipAddress}</span>
                  )}
                </div>

                {ev.lastError && (
                  <div className="border-l border-[#C47C82]/70 pl-2.5 font-mono text-[11px] text-[#C47C82] line-clamp-1">
                    {ev.lastError}
                  </div>
                )}
              </div>

              <div className="shrink-0 flex items-center gap-3 pt-0.5">
                <div className="text-right space-y-0.5">
                  <Badge appearance="inline" variant={getProcessingStatusTone(ev.processingStatus)} dot>
                    {ev.processingStatus}
                  </Badge>
                  {ev.retryCount > 0 && (
                    <div className="font-mono text-[10px] text-[#D6A66F]">
                      retry {ev.retryCount}/{ev.maxRetries}
                    </div>
                  )}
                </div>
                <ArrowUpRight className="h-3.5 w-3.5 text-[#A88EAF]/45 transition-all group-hover:translate-x-0.5 group-hover:-translate-y-0.5 group-hover:text-[#D8C8DC]" />
              </div>
            </div>
          </button>
        );
      })}
    </div>
  );
}
