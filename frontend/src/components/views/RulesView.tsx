import { useState } from "react";
import { Loader2, Pencil, Plus, Power } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { apiClient } from "@/lib/api";
import { getAlertSeverityTone } from "@/lib/formatters";
import type { DetectionRuleDto, UserRole } from "@/types/api";

interface RulesViewProps {
  userRole: UserRole;
  rules: DetectionRuleDto[];
  isLoading: boolean;
  errorMessage: string | null;
  onCreateRule: () => void;
  onEditRule: (rule: DetectionRuleDto) => void;
  onRuleToggled: (rule: DetectionRuleDto) => void;
  onErrorNotice: (message: string) => void;
}

export function RulesView({
  userRole,
  rules,
  isLoading,
  errorMessage,
  onCreateRule,
  onEditRule,
  onRuleToggled,
  onErrorNotice,
}: RulesViewProps) {
  const canManageRules = userRole === "Admin";
  const [togglingId, setTogglingId] = useState<string | null>(null);

  const enabledCount = rules.filter((r) => r.isEnabled).length;

  const handleToggle = async (rule: DetectionRuleDto) => {
    setTogglingId(rule.id);
    try {
      const updated = await apiClient.updateRule(rule.id, {
        isEnabled: !rule.isEnabled,
      });
      onRuleToggled(updated);
    } catch (err) {
      onErrorNotice(err instanceof Error ? err.message : "Failed to toggle detection rule.");
    } finally {
      setTogglingId(null);
    }
  };

  return (
    <div className="eh-fade-in space-y-6">
      <div className="border-y border-[#2D2132] bg-[#18131E] px-4 py-3.5 flex flex-wrap items-center justify-between gap-4">
        <div className="flex items-center gap-5 font-mono text-[11px] text-[#A88EAF]">
          <span>
            <strong className="text-[#E9E1E8] font-medium">{enabledCount}</strong> enabled
          </span>
          <span className="text-[#39283D]">/</span>
          <span>
            <strong className="text-[#A88EAF] font-medium">
              {rules.length - enabledCount}
            </strong>{" "}
            disabled
          </span>
        </div>

        {canManageRules ? (
          <Button variant="default" size="sm" onClick={onCreateRule}>
            <Plus className="h-3.5 w-3.5" />
            New Detection Rule
          </Button>
        ) : (
          <Badge variant="muted" dot>
            Read-Only · Admin Required to Edit Rules
          </Badge>
        )}
      </div>

      {errorMessage ? (
        <div className="border-l-2 border-[#C47C82] bg-[#1B1521] p-5 text-xs text-[#C47C82]">
          {errorMessage}
        </div>
      ) : isLoading && rules.length === 0 ? (
        <div className="border-y border-[#2D2132] py-16 flex items-center justify-center gap-2.5 text-xs text-[#A88EAF]">
          <Loader2 className="h-4 w-4 animate-spin" />
          Loading detection policies...
        </div>
      ) : rules.length === 0 ? (
        <div className="border-y border-dashed border-[#332437] py-16 text-center space-y-3">
          <div className="font-serif text-2xl text-[#D8C8DC]">
            No detection rules configured
          </div>
          <p className="text-xs text-[#A88EAF] max-w-md mx-auto">
            Create threshold, severity-match, or field-pattern policies to evaluate incoming events.
          </p>
          {canManageRules && (
            <Button variant="default" size="sm" onClick={onCreateRule}>
              <Plus className="h-3.5 w-3.5" />
              Create First Rule
            </Button>
          )}
        </div>
      ) : (
        <div className="border-y border-[#2D2132]">
          <Table>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>Policy</TableHead>
                <TableHead>Type</TableHead>
                <TableHead>Event Pattern</TableHead>
                <TableHead>Evaluation Criteria</TableHead>
                <TableHead>Alert Severity</TableHead>
                <TableHead>State</TableHead>
                <TableHead className="text-right">Controls</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {rules.map((rule) => {
                const isToggling = togglingId === rule.id;
                let criteriaSummary = `${rule.thresholdCount} / ${rule.windowSeconds}s`;
                if (rule.conditionType === "Threshold" && rule.groupByField) {
                  criteriaSummary = `${rule.thresholdCount} in ${rule.windowSeconds}s · by ${rule.groupByField}`;
                } else if (rule.conditionType === "SeverityMatch" && rule.minimumSeverity) {
                  criteriaSummary = `Min severity ${rule.minimumSeverity}`;
                } else if (rule.conditionType === "FieldPattern" && rule.matchField) {
                  criteriaSummary = `${rule.matchField} ~ ${rule.matchPattern ?? "*"}`;
                }

                return (
                  <TableRow key={rule.id} className={!rule.isEnabled ? "opacity-65" : undefined}>
                    <TableCell className="max-w-sm">
                      <div className="font-medium text-[#E9E1E8]">{rule.name}</div>
                      <div className="text-[11px] text-[#A88EAF] line-clamp-1 mt-0.5">
                        {rule.description}
                      </div>
                    </TableCell>
                    <TableCell>
                      <Badge appearance="inline" variant="lavender">
                        {rule.conditionType}
                      </Badge>
                    </TableCell>
                    <TableCell className="font-mono text-[11px] text-[#D8C8DC]">
                      {rule.eventTypePattern}
                    </TableCell>
                    <TableCell className="font-mono text-[11px] text-[#A88EAF]">
                      <div>{criteriaSummary}</div>
                      <div className="text-[10px] text-[#A88EAF]/65">
                        cooldown {rule.cooldownSeconds}s
                      </div>
                    </TableCell>
                    <TableCell>
                      <Badge appearance="inline" variant={getAlertSeverityTone(rule.resultingSeverity)}>
                        {rule.resultingSeverity}
                      </Badge>
                    </TableCell>
                    <TableCell>
                      <Badge
                        appearance="inline"
                        variant={rule.isEnabled ? "neutral" : "muted"}
                        dot
                      >
                        {rule.isEnabled ? "Enabled" : "Disabled"}
                      </Badge>
                    </TableCell>
                    <TableCell className="text-right">
                      {canManageRules ? (
                        <div className="inline-flex items-center gap-1.5">
                          <Button
                            variant={rule.isEnabled ? "secondary" : "amber"}
                            size="xs"
                            disabled={isToggling}
                            onClick={() => void handleToggle(rule)}
                          >
                            {isToggling ? (
                              <Loader2 className="h-3 w-3 animate-spin" />
                            ) : (
                              <Power className="h-3 w-3" />
                            )}
                            {rule.isEnabled ? "Disable" : "Enable"}
                          </Button>
                          <Button
                            variant="ghost"
                            size="xs"
                            onClick={() => onEditRule(rule)}
                          >
                            <Pencil className="h-3 w-3" />
                            Edit
                          </Button>
                        </div>
                      ) : (
                        <span className="font-mono text-[10px] uppercase tracking-[0.08em] text-[#A88EAF]/60">
                          Read-only
                        </span>
                      )}
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
        </div>
      )}
    </div>
  );
}
