import { useEffect, useState, type FormEvent } from "react";
import { Loader2, Save } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Drawer } from "@/components/ui/drawer";
import { Input, Select, Textarea } from "@/components/ui/form-controls";
import { apiClient } from "@/lib/api";
import type {
  AlertSeverity,
  DetectionRuleDto,
  EventSeverity,
  RuleConditionType,
} from "@/types/api";

interface RuleEditorDrawerProps {
  open: boolean;
  editingRule: DetectionRuleDto | null;
  onClose: () => void;
  onSaved: (rule: DetectionRuleDto, isNew: boolean) => void;
}

const CONDITION_TYPES: RuleConditionType[] = ["Threshold", "SeverityMatch", "FieldPattern"];
const EVENT_SEVERITIES: EventSeverity[] = ["Info", "Low", "Medium", "High", "Critical"];
const ALERT_SEVERITIES: AlertSeverity[] = ["Low", "Medium", "High", "Critical"];
const GROUP_BY_FIELDS = ["Actor", "IpAddress", "Source", "Target", "CorrelationId"];
const MATCH_FIELDS = ["PayloadJson", "Target", "Actor", "Source", "IpAddress", "CorrelationId"];

export function RuleEditorDrawer({
  open,
  editingRule,
  onClose,
  onSaved,
}: RuleEditorDrawerProps) {
  const isEditing = editingRule !== null;

  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [conditionType, setConditionType] = useState<RuleConditionType>("Threshold");
  const [eventTypePattern, setEventTypePattern] = useState("");
  const [sourcePattern, setSourcePattern] = useState("");
  const [minimumSeverity, setMinimumSeverity] = useState<EventSeverity | "">("Info");
  const [groupByField, setGroupByField] = useState("Actor");
  const [thresholdCount, setThresholdCount] = useState("5");
  const [windowSeconds, setWindowSeconds] = useState("300");
  const [matchField, setMatchField] = useState("PayloadJson");
  const [matchPattern, setMatchPattern] = useState("");
  const [resultingSeverity, setResultingSeverity] = useState<AlertSeverity>("High");
  const [cooldownSeconds, setCooldownSeconds] = useState("300");
  const [isEnabled, setIsEnabled] = useState(true);

  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!open) return;
    setError(null);

    if (editingRule) {
      setName(editingRule.name);
      setDescription(editingRule.description);
      setConditionType(editingRule.conditionType);
      setEventTypePattern(editingRule.eventTypePattern);
      setSourcePattern(editingRule.sourcePattern ?? "");
      setMinimumSeverity(editingRule.minimumSeverity ?? "");
      setGroupByField(editingRule.groupByField ?? "Actor");
      setThresholdCount(String(editingRule.thresholdCount));
      setWindowSeconds(String(editingRule.windowSeconds));
      setMatchField(editingRule.matchField ?? "PayloadJson");
      setMatchPattern(editingRule.matchPattern ?? "");
      setResultingSeverity(editingRule.resultingSeverity);
      setCooldownSeconds(String(editingRule.cooldownSeconds));
      setIsEnabled(editingRule.isEnabled);
    } else {
      setName("");
      setDescription("");
      setConditionType("Threshold");
      setEventTypePattern("auth.login.failed");
      setSourcePattern("");
      setMinimumSeverity("Info");
      setGroupByField("Actor");
      setThresholdCount("5");
      setWindowSeconds("300");
      setMatchField("PayloadJson");
      setMatchPattern("");
      setResultingSeverity("High");
      setCooldownSeconds("300");
      setIsEnabled(true);
    }
  }, [open, editingRule]);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);

    const parsedThreshold = Number.parseInt(thresholdCount, 10);
    const parsedWindow = Number.parseInt(windowSeconds, 10);
    const parsedCooldown = Number.parseInt(cooldownSeconds, 10);

    if (!name.trim()) {
      setError("Rule name is required.");
      return;
    }
    if (Number.isNaN(parsedThreshold) || parsedThreshold < 1) {
      setError("Threshold count must be at least 1.");
      return;
    }
    if (Number.isNaN(parsedWindow) || parsedWindow < 1) {
      setError("Window seconds must be at least 1.");
      return;
    }
    if (Number.isNaN(parsedCooldown) || parsedCooldown < 0) {
      setError("Cooldown seconds cannot be negative.");
      return;
    }

    if (!isEditing) {
      if (!eventTypePattern.trim()) {
        setError("EventType pattern is required.");
        return;
      }
      if (conditionType === "Threshold" && !groupByField.trim()) {
        setError("Threshold rules require a Group By field.");
        return;
      }
      if (conditionType === "SeverityMatch" && !minimumSeverity) {
        setError("SeverityMatch rules require a Minimum Severity.");
        return;
      }
      if (conditionType === "FieldPattern" && (!matchField.trim() || !matchPattern.trim())) {
        setError("FieldPattern rules require both Match Field and Match Pattern.");
        return;
      }
    }

    setSaving(true);
    try {
      if (isEditing && editingRule) {
        const updated = await apiClient.updateRule(editingRule.id, {
          name: name.trim(),
          description: description.trim(),
          isEnabled,
          resultingSeverity,
          thresholdCount: parsedThreshold,
          windowSeconds: parsedWindow,
          cooldownSeconds: parsedCooldown,
        });
        onSaved(updated, false);
      } else {
        const created = await apiClient.createRule({
          name: name.trim(),
          description: description.trim(),
          conditionType,
          eventTypePattern: eventTypePattern.trim(),
          sourcePattern: sourcePattern.trim() || null,
          minimumSeverity:
            conditionType === "SeverityMatch"
              ? (minimumSeverity as EventSeverity)
              : minimumSeverity || null,
          groupByField: conditionType === "Threshold" ? groupByField : null,
          thresholdCount: parsedThreshold,
          windowSeconds: parsedWindow,
          matchField: conditionType === "FieldPattern" ? matchField : null,
          matchPattern: conditionType === "FieldPattern" ? matchPattern.trim() : null,
          resultingSeverity,
          cooldownSeconds: parsedCooldown,
          isEnabled,
        });
        onSaved(created, true);
      }
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to save detection rule.");
    } finally {
      setSaving(false);
    }
  };

  return (
    <Drawer
      open={open}
      onClose={onClose}
      eyebrow={isEditing ? "Policy Engine // Edit Rule" : "Policy Engine // Create Rule"}
      title={isEditing ? "Edit Detection Rule" : "Create Detection Rule"}
      subtitle={
        isEditing && editingRule
          ? `PATCH /api/rules/${editingRule.id}`
          : "POST /api/rules · Evaluated continuously by Worker Service"
      }
      footer={
        <div className="flex items-center justify-end gap-2">
          <Button type="button" variant="ghost" onClick={onClose} disabled={saving}>
            Cancel
          </Button>
          <Button type="submit" form="rule-editor-form" disabled={saving}>
            {saving ? (
              <Loader2 className="h-3.5 w-3.5 animate-spin" />
            ) : (
              <Save className="h-3.5 w-3.5" />
            )}
            {saving ? "Saving..." : isEditing ? "Save Changes" : "Create Rule"}
          </Button>
        </div>
      }
    >
      <form id="rule-editor-form" onSubmit={(e) => void handleSubmit(e)} className="space-y-5">
        {error && (
          <div className="border-l-2 border-[#C47C82] bg-[#C47C82]/10 px-4 py-3 text-xs text-[#C47C82]">
            {error}
          </div>
        )}

        <div className="space-y-4">
          <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
            01 · Rule Metadata
          </div>

          <label className="space-y-1.5 block">
            <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
              Rule Name <span className="text-[#C47C82]">*</span>
            </span>
            <Input
              value={name}
              onChange={(e) => setName(e.target.value)}
              maxLength={128}
              placeholder="e.g. Brute Force SSH by IP"
              required
            />
          </label>

          <label className="space-y-1.5 block">
            <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
              Description
            </span>
            <Textarea
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              maxLength={512}
              rows={3}
              placeholder="Describe what threat behavior this rule detects..."
            />
          </label>
        </div>

        <div className="border-t border-[#291E2D] pt-5 space-y-4">
          <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
            02 · Condition Matcher
          </div>

          {isEditing && editingRule ? (
            <div className="border border-[#2D2132] bg-[#141018] p-4 space-y-2 text-xs">
              <div className="font-mono text-[9.5px] uppercase tracking-[0.12em] text-[#A88EAF]/80">
                Immutable Pattern Definition
              </div>
              <div className="grid grid-cols-2 gap-2.5 font-mono text-[11px]">
                <div>
                  <span className="text-[#A88EAF]">Type: </span>
                  <span className="text-[#E9E1E8]">{editingRule.conditionType}</span>
                </div>
                <div>
                  <span className="text-[#A88EAF]">Event: </span>
                  <span className="text-[#E9E1E8]">{editingRule.eventTypePattern}</span>
                </div>
                {editingRule.groupByField && (
                  <div>
                    <span className="text-[#A88EAF]">GroupBy: </span>
                    <span className="text-[#E9E1E8]">{editingRule.groupByField}</span>
                  </div>
                )}
                {editingRule.matchField && (
                  <div className="col-span-2">
                    <span className="text-[#A88EAF]">Match: </span>
                    <span className="text-[#E9E1E8]">
                      {editingRule.matchField} ~ {editingRule.matchPattern}
                    </span>
                  </div>
                )}
              </div>
            </div>
          ) : (
            <>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <label className="space-y-1.5 block">
                  <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                    Condition Type
                  </span>
                  <Select
                    value={conditionType}
                    onChange={(e) => setConditionType(e.target.value as RuleConditionType)}
                  >
                    {CONDITION_TYPES.map((ct) => (
                      <option key={ct} value={ct}>
                        {ct}
                      </option>
                    ))}
                  </Select>
                </label>

                <label className="space-y-1.5 block">
                  <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                    Event Type Pattern <span className="text-[#C47C82]">*</span>
                  </span>
                  <Input
                    value={eventTypePattern}
                    onChange={(e) => setEventTypePattern(e.target.value)}
                    maxLength={128}
                    className="font-mono"
                    placeholder="e.g. *login*fail*"
                    required
                  />
                </label>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <label className="space-y-1.5 block">
                  <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                    Source Pattern (optional)
                  </span>
                  <Input
                    value={sourcePattern}
                    onChange={(e) => setSourcePattern(e.target.value)}
                    maxLength={128}
                    className="font-mono"
                    placeholder="e.g. identity-*"
                  />
                </label>

                <label className="space-y-1.5 block">
                  <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                    Minimum Severity
                    {conditionType === "SeverityMatch" && (
                      <span className="text-[#C47C82]"> *</span>
                    )}
                  </span>
                  <Select
                    value={minimumSeverity}
                    onChange={(e) => setMinimumSeverity(e.target.value as EventSeverity | "")}
                  >
                    {conditionType !== "SeverityMatch" && <option value="">Any severity</option>}
                    {EVENT_SEVERITIES.map((sev) => (
                      <option key={sev} value={sev}>
                        {sev}
                      </option>
                    ))}
                  </Select>
                </label>
              </div>

              {conditionType === "Threshold" && (
                <label className="space-y-1.5 block">
                  <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                    Group By Field <span className="text-[#C47C82]">*</span>
                  </span>
                  <Select
                    value={groupByField}
                    onChange={(e) => setGroupByField(e.target.value)}
                  >
                    {GROUP_BY_FIELDS.map((field) => (
                      <option key={field} value={field}>
                        {field}
                      </option>
                    ))}
                  </Select>
                </label>
              )}

              {conditionType === "FieldPattern" && (
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                  <label className="space-y-1.5 block">
                    <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                      Match Field <span className="text-[#C47C82]">*</span>
                    </span>
                    <Select
                      value={matchField}
                      onChange={(e) => setMatchField(e.target.value)}
                    >
                      {MATCH_FIELDS.map((field) => (
                        <option key={field} value={field}>
                          {field}
                        </option>
                      ))}
                    </Select>
                  </label>

                  <label className="space-y-1.5 block">
                    <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                      Match Pattern <span className="text-[#C47C82]">*</span>
                    </span>
                    <Input
                      value={matchPattern}
                      onChange={(e) => setMatchPattern(e.target.value)}
                      maxLength={256}
                      className="font-mono"
                      placeholder="e.g. Domain Admins|*sudo*"
                    />
                  </label>
                </div>
              )}
            </>
          )}
        </div>

        <div className="border-t border-[#291E2D] pt-5 space-y-4">
          <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
            03 · Thresholds &amp; Response
          </div>

          <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
            <label className="space-y-1.5 block">
              <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                Threshold
              </span>
              <Input
                type="number"
                min={1}
                value={thresholdCount}
                onChange={(e) => setThresholdCount(e.target.value)}
                className="font-mono"
              />
            </label>

            <label className="space-y-1.5 block">
              <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                Window (s)
              </span>
              <Input
                type="number"
                min={1}
                value={windowSeconds}
                onChange={(e) => setWindowSeconds(e.target.value)}
                className="font-mono"
              />
            </label>

            <label className="space-y-1.5 block">
              <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                Cooldown (s)
              </span>
              <Input
                type="number"
                min={0}
                value={cooldownSeconds}
                onChange={(e) => setCooldownSeconds(e.target.value)}
                className="font-mono"
              />
            </label>

            <label className="space-y-1.5 block">
              <span className="font-mono text-[10px] uppercase tracking-[0.1em] text-[#A88EAF]">
                Alert Severity
              </span>
              <Select
                value={resultingSeverity}
                onChange={(e) => setResultingSeverity(e.target.value as AlertSeverity)}
              >
                {ALERT_SEVERITIES.map((sev) => (
                  <option key={sev} value={sev}>
                    {sev}
                  </option>
                ))}
              </Select>
            </label>
          </div>

          <label className="flex items-center gap-2.5 pt-1 cursor-pointer">
            <input
              type="checkbox"
              checked={isEnabled}
              onChange={(e) => setIsEnabled(e.target.checked)}
              className="h-3.5 w-3.5 accent-[#D8C8DC] cursor-pointer"
            />
            <span className="text-xs text-[#E9E1E8]">
              Rule enabled for active worker evaluation
            </span>
          </label>
        </div>
      </form>
    </Drawer>
  );
}
