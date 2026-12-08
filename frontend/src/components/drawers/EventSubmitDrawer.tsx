import { useState, type FormEvent } from "react";
import { Loader2, Send } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Drawer } from "@/components/ui/drawer";
import { Input, Select, Textarea } from "@/components/ui/form-controls";
import { apiClient } from "@/lib/api";
import type { EventSeverity, IngestEventRequest, IngestEventResponse } from "@/types/api";

interface EventSubmitDrawerProps {
  open: boolean;
  onClose: () => void;
  onSubmitted: (response: IngestEventResponse, eventType: string) => void;
}

const SEVERITIES: EventSeverity[] = ["Info", "Low", "Medium", "High", "Critical"];

const PRESETS: { label: string; values: IngestEventRequest }[] = [
  {
    label: "Failed Login",
    values: {
      eventType: "auth.login.failed",
      source: "identity-api",
      severity: "Low",
      actor: "alice",
      target: "vpn-gateway",
      ipAddress: "10.0.4.25",
      payloadJson: JSON.stringify({ reason: "invalid_password", method: "ssh" }, null, 2),
    },
  },
  {
    label: "Account Lockout",
    values: {
      eventType: "auth.account.locked",
      source: "active-directory",
      severity: "High",
      actor: "alice",
      target: "corp-dc01",
      ipAddress: "10.0.4.25",
      payloadJson: JSON.stringify({ lockoutDurationMinutes: 15, failedAttempts: 5 }, null, 2),
    },
  },
  {
    label: "Privileged Access",
    values: {
      eventType: "iam.privileged_access.changed",
      source: "iam-directory",
      severity: "High",
      actor: "ops_admin",
      target: "Domain Admins",
      ipAddress: "10.0.1.8",
      payloadJson: JSON.stringify({ action: "member_added", account: "svc_deploy" }, null, 2),
    },
  },
  {
    label: "Service Stopped",
    values: {
      eventType: "windows.service.stopped",
      source: "win-host-01",
      severity: "Medium",
      actor: "SYSTEM",
      target: "EventLog",
      ipAddress: "10.0.2.14",
      payloadJson: JSON.stringify({ serviceName: "EventLog", exitCode: 1067 }, null, 2),
    },
  },
];

export function EventSubmitDrawer({ open, onClose, onSubmitted }: EventSubmitDrawerProps) {
  const [eventType, setEventType] = useState("auth.login.failed");
  const [source, setSource] = useState("identity-api");
  const [severity, setSeverity] = useState<EventSeverity>("Low");
  const [actor, setActor] = useState("");
  const [target, setTarget] = useState("");
  const [ipAddress, setIpAddress] = useState("");
  const [correlationId, setCorrelationId] = useState("");
  const [payloadJson, setPayloadJson] = useState("{\n  \n}");

  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const applyPreset = (preset: IngestEventRequest) => {
    setEventType(preset.eventType);
    setSource(preset.source);
    setSeverity(preset.severity);
    setActor(preset.actor ?? "");
    setTarget(preset.target ?? "");
    setIpAddress(preset.ipAddress ?? "");
    setCorrelationId(preset.correlationId ?? "");
    setPayloadJson(preset.payloadJson ?? "{}");
    setError(null);
  };

  const formatPayload = () => {
    const trimmed = payloadJson.trim();
    if (!trimmed) {
      setPayloadJson("{}");
      setError(null);
      return;
    }
    try {
      const formatted = JSON.stringify(JSON.parse(trimmed), null, 2);
      setPayloadJson(formatted);
      setError(null);
    } catch {
      setError("Payload JSON is invalid. Fix syntax before formatting or submitting.");
    }
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);

    const trimmedType = eventType.trim();
    const trimmedSource = source.trim();
    if (!trimmedType) {
      setError("Event Type is required.");
      return;
    }
    if (!trimmedSource) {
      setError("Source is required.");
      return;
    }

    const trimmedPayload = payloadJson.trim();
    if (trimmedPayload) {
      try {
        JSON.parse(trimmedPayload);
      } catch {
        setError("Payload JSON must be valid JSON.");
        return;
      }
    }

    setSubmitting(true);
    try {
      const response = await apiClient.ingestEvent({
        eventType: trimmedType,
        source: trimmedSource,
        severity,
        actor: actor.trim() || null,
        target: target.trim() || null,
        ipAddress: ipAddress.trim() || null,
        correlationId: correlationId.trim() || null,
        payloadJson: trimmedPayload || "{}",
      });
      onSubmitted(response, trimmedType);
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to submit event.");
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Drawer
      open={open}
      onClose={onClose}
      eyebrow="Ingestion // POST /api/events"
      title="Submit Security Event"
      subtitle="Queued into SQLite for asynchronous detection evaluation"
      footer={
        <div className="flex items-center justify-end gap-2">
          <Button type="button" variant="ghost" onClick={onClose} disabled={submitting}>
            Cancel
          </Button>
          <Button type="submit" form="ingest-event-form" disabled={submitting}>
            {submitting ? (
              <Loader2 className="h-3.5 w-3.5 animate-spin" />
            ) : (
              <Send className="h-3.5 w-3.5" />
            )}
            {submitting ? "Submitting..." : "Ingest Event"}
          </Button>
        </div>
      }
    >
      <form id="ingest-event-form" onSubmit={(e) => void handleSubmit(e)} className="space-y-6">
        <div className="space-y-2.5">
          <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
            Scenario Presets
          </div>
          <div className="grid grid-cols-2 sm:grid-cols-4 gap-1.5">
            {PRESETS.map((preset) => (
              <button
                key={preset.label}
                type="button"
                onClick={() => applyPreset(preset.values)}
                className="border border-[#332437] bg-[#141018] px-2.5 py-2 text-left text-[11px] text-[#D8C8DC] transition-colors hover:border-[#A88EAF]/60 hover:bg-[#241B29] cursor-pointer"
              >
                {preset.label}
              </button>
            ))}
          </div>
        </div>

        {error && (
          <div className="border-l-2 border-[#C47C82] bg-[#C47C82]/10 px-4 py-3 text-xs text-[#C47C82]">
            {error}
          </div>
        )}

        <div className="border-t border-[#291E2D] pt-5 space-y-4">
          <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
            01 · Event Identity
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <label className="space-y-1.5 block">
              <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                Event Type <span className="text-[#C47C82]">*</span>
              </span>
              <Input
                value={eventType}
                onChange={(e) => setEventType(e.target.value)}
                placeholder="e.g. auth.login.failed"
                maxLength={128}
                className="font-mono"
                required
              />
            </label>

            <label className="space-y-1.5 block">
              <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                Source <span className="text-[#C47C82]">*</span>
              </span>
              <Input
                value={source}
                onChange={(e) => setSource(e.target.value)}
                placeholder="e.g. identity-api"
                maxLength={128}
                required
              />
            </label>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
            <label className="space-y-1.5 block">
              <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                Severity
              </span>
              <Select
                value={severity}
                onChange={(e) => setSeverity(e.target.value as EventSeverity)}
              >
                {SEVERITIES.map((s) => (
                  <option key={s} value={s}>
                    {s}
                  </option>
                ))}
              </Select>
            </label>

            <label className="space-y-1.5 block">
              <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                Correlation ID
              </span>
              <Input
                value={correlationId}
                onChange={(e) => setCorrelationId(e.target.value)}
                placeholder="Optional trace ID"
                maxLength={128}
                className="font-mono"
              />
            </label>
          </div>
        </div>

        <div className="border-t border-[#291E2D] pt-5 space-y-4">
          <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
            02 · Subject Attribution
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <label className="space-y-1.5 block">
              <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                Actor / User
              </span>
              <Input
                value={actor}
                onChange={(e) => setActor(e.target.value)}
                placeholder="alice"
                maxLength={128}
                className="font-mono"
              />
            </label>

            <label className="space-y-1.5 block">
              <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                Target
              </span>
              <Input
                value={target}
                onChange={(e) => setTarget(e.target.value)}
                placeholder="Domain Admins"
                maxLength={256}
              />
            </label>

            <label className="space-y-1.5 block">
              <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                IP Address
              </span>
              <Input
                value={ipAddress}
                onChange={(e) => setIpAddress(e.target.value)}
                placeholder="10.0.4.25"
                maxLength={64}
                className="font-mono"
              />
            </label>
          </div>
        </div>

        <div className="border-t border-[#291E2D] pt-5 space-y-2">
          <div className="flex items-center justify-between">
            <span className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
              03 · Structured Payload JSON
            </span>
            <button
              type="button"
              onClick={formatPayload}
              className="font-mono text-[10px] uppercase tracking-[0.08em] text-[#D8C8DC] hover:text-[#E9E1E8] cursor-pointer"
            >
              Format JSON
            </button>
          </div>
          <Textarea
            value={payloadJson}
            onChange={(e) => setPayloadJson(e.target.value)}
            rows={6}
            className="font-mono text-[11px] leading-relaxed"
            placeholder='{"detail": "value"}'
          />
        </div>
      </form>
    </Drawer>
  );
}
