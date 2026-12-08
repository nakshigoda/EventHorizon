import { useCallback, useEffect, useState, type FormEvent } from "react";
import { Loader2, Save, Settings, UserPlus } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input, Select } from "@/components/ui/form-controls";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { apiClient } from "@/lib/api";
import { formatTimestamp } from "@/lib/formatters";
import type {
  AuthUserDto,
  SystemConfigDto,
  UserRole,
  UserSummaryDto,
} from "@/types/api";

interface AdminViewProps {
  currentUser: AuthUserDto;
  refreshToken: number;
  onSuccessNotice: (message: string) => void;
  onErrorNotice: (message: string) => void;
}

const ROLES: UserRole[] = ["Viewer", "SecurityAnalyst", "Admin"];

export function AdminView({
  currentUser,
  refreshToken,
  onSuccessNotice,
  onErrorNotice,
}: AdminViewProps) {
  const [users, setUsers] = useState<UserSummaryDto[]>([]);
  const [config, setConfig] = useState<SystemConfigDto | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  // Create user state
  const [username, setUsername] = useState("");
  const [displayName, setDisplayName] = useState("");
  const [password, setPassword] = useState("");
  const [role, setRole] = useState<UserRole>("SecurityAnalyst");
  const [creatingUser, setCreatingUser] = useState(false);
  const [updatingUserId, setUpdatingUserId] = useState<string | null>(null);

  // Config form state
  const [pollIntervalSeconds, setPollIntervalSeconds] = useState(3);
  const [batchSize, setBatchSize] = useState(25);
  const [defaultMaxRetries, setDefaultMaxRetries] = useState(3);
  const [retryBackoffBaseSeconds, setRetryBackoffBaseSeconds] = useState(5);
  const [leaseDurationSeconds, setLeaseDurationSeconds] = useState(30);
  const [savingConfig, setSavingConfig] = useState(false);

  const loadAdminData = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const [usersList, sysConfig] = await Promise.all([
        apiClient.listUsers(),
        apiClient.getSystemConfig(),
      ]);
      setUsers(usersList);
      setConfig(sysConfig);
      setPollIntervalSeconds(sysConfig.pollIntervalSeconds);
      setBatchSize(sysConfig.batchSize);
      setDefaultMaxRetries(sysConfig.defaultMaxRetries);
      setRetryBackoffBaseSeconds(sysConfig.retryBackoffBaseSeconds);
      setLeaseDurationSeconds(sysConfig.leaseDurationSeconds);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Failed to load administration console."
      );
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadAdminData();
  }, [loadAdminData, refreshToken]);

  const handleCreateUser = async (e: FormEvent) => {
    e.preventDefault();
    if (!username.trim() || !displayName.trim() || !password) {
      onErrorNotice("Provide username, display name, and password.");
      return;
    }

    setCreatingUser(true);
    try {
      const created = await apiClient.createUser({
        username: username.trim(),
        displayName: displayName.trim(),
        password,
        role,
      });
      setUsername("");
      setDisplayName("");
      setPassword("");
      onSuccessNotice(`User "${created.username}" (${created.role}) created.`);
      await loadAdminData();
    } catch (err) {
      onErrorNotice(err instanceof Error ? err.message : "Failed to create user.");
    } finally {
      setCreatingUser(false);
    }
  };

  const handleUpdateUser = async (
    user: UserSummaryDto,
    patch: { role?: UserRole; isActive?: boolean }
  ) => {
    setUpdatingUserId(user.id);
    try {
      const updated = await apiClient.updateUser(user.id, patch);
      setUsers((prev) => prev.map((u) => (u.id === updated.id ? updated : u)));
      onSuccessNotice(`Updated user "${updated.username}".`);
    } catch (err) {
      onErrorNotice(err instanceof Error ? err.message : "Failed to update user.");
    } finally {
      setUpdatingUserId(null);
    }
  };

  const handleSaveConfig = async (e: FormEvent) => {
    e.preventDefault();
    setSavingConfig(true);
    try {
      const updated = await apiClient.updateSystemConfig({
        pollIntervalSeconds: Number(pollIntervalSeconds),
        batchSize: Number(batchSize),
        defaultMaxRetries: Number(defaultMaxRetries),
        retryBackoffBaseSeconds: Number(retryBackoffBaseSeconds),
        leaseDurationSeconds: Number(leaseDurationSeconds),
      });
      setConfig(updated);
      onSuccessNotice("Worker & pipeline configuration saved.");
    } catch (err) {
      onErrorNotice(
        err instanceof Error ? err.message : "Failed to save system configuration."
      );
    } finally {
      setSavingConfig(false);
    }
  };

  return (
    <div className="eh-fade-in space-y-10">
      {error && (
        <div className="border border-[#C47C82]/40 bg-[#C47C82]/8 px-4 py-3 text-xs text-[#E9E1E8]">
          {error}
        </div>
      )}

      {/* Worker & Pipeline Configuration */}
      <section className="border border-[#332437] bg-[#18131E] p-6 space-y-5">
        <div className="flex flex-wrap items-start justify-between gap-4 border-b border-[#2D2132] pb-4">
          <div>
            <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
              Runtime Orchestration Parameters
            </div>
            <h3 className="mt-1 font-serif text-[24px] text-[#E9E1E8]">
              Worker &amp; Pipeline Configuration
            </h3>
          </div>
          {config && (
            <div className="font-mono text-[10px] text-[#A88EAF] text-right">
              <div>Last updated by {config.updatedBy}</div>
              <div>{formatTimestamp(config.updatedAt)}</div>
            </div>
          )}
        </div>

        <form onSubmit={handleSaveConfig} className="space-y-5">
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-4">
            <div className="space-y-1.5">
              <label className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Poll Interval (sec)
              </label>
              <Input
                type="number"
                min={1}
                max={300}
                value={pollIntervalSeconds}
                onChange={(e) => setPollIntervalSeconds(Number(e.target.value))}
                disabled={savingConfig || loading}
              />
            </div>

            <div className="space-y-1.5">
              <label className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Batch Size
              </label>
              <Input
                type="number"
                min={1}
                max={500}
                value={batchSize}
                onChange={(e) => setBatchSize(Number(e.target.value))}
                disabled={savingConfig || loading}
              />
            </div>

            <div className="space-y-1.5">
              <label className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Default Max Retries
              </label>
              <Input
                type="number"
                min={0}
                max={20}
                value={defaultMaxRetries}
                onChange={(e) => setDefaultMaxRetries(Number(e.target.value))}
                disabled={savingConfig || loading}
              />
            </div>

            <div className="space-y-1.5">
              <label className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Retry Backoff Base (sec)
              </label>
              <Input
                type="number"
                min={1}
                max={3600}
                value={retryBackoffBaseSeconds}
                onChange={(e) => setRetryBackoffBaseSeconds(Number(e.target.value))}
                disabled={savingConfig || loading}
              />
            </div>

            <div className="space-y-1.5">
              <label className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Lease Duration (sec)
              </label>
              <Input
                type="number"
                min={5}
                max={3600}
                value={leaseDurationSeconds}
                onChange={(e) => setLeaseDurationSeconds(Number(e.target.value))}
                disabled={savingConfig || loading}
              />
            </div>
          </div>

          <div className="flex items-center justify-between pt-2 border-t border-[#281E2E]">
            <div className="flex items-center gap-2 text-xs text-[#A88EAF]">
              <Settings className="h-3.5 w-3.5" />
              <span>
                Changes apply immediately to subsequent worker polling and ingestion batches.
              </span>
            </div>
            <Button type="submit" size="sm" disabled={savingConfig || loading}>
              {savingConfig ? (
                <>
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  Saving...
                </>
              ) : (
                <>
                  <Save className="h-3.5 w-3.5" />
                  Save Configuration
                </>
              )}
            </Button>
          </div>
        </form>
      </section>

      {/* User & RBAC Management */}
      <section className="grid grid-cols-1 lg:grid-cols-12 gap-8 items-start">
        <div className="lg:col-span-8 space-y-4">
          <div>
            <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
              Access Control Directory
            </div>
            <h3 className="mt-1 font-serif text-[24px] text-[#E9E1E8]">
              Platform Users ({users.length})
            </h3>
          </div>

          <div className="border border-[#332437] bg-[#18131E]">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Operator</TableHead>
                  <TableHead>Role</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead>Last Login</TableHead>
                  <TableHead className="text-right">Controls</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {users.map((user) => {
                  const isSelf = user.id === currentUser.id;
                  const busy = updatingUserId === user.id;
                  return (
                    <TableRow key={user.id}>
                      <TableCell>
                        <div className="font-mono text-xs text-[#E9E1E8]">
                          {user.username}
                          {isSelf && (
                            <span className="ml-2 text-[10px] text-[#D8C8DC]">(you)</span>
                          )}
                        </div>
                        <div className="text-[11px] text-[#A88EAF]">{user.displayName}</div>
                      </TableCell>
                      <TableCell>
                        <Select
                          value={user.role}
                          disabled={busy || isSelf}
                          onChange={(e) =>
                            void handleUpdateUser(user, {
                              role: e.target.value as UserRole,
                            })
                          }
                          className="h-7 w-40 text-[11px]"
                        >
                          {ROLES.map((r) => (
                            <option key={r} value={r}>
                              {r}
                            </option>
                          ))}
                        </Select>
                      </TableCell>
                      <TableCell>
                        <Badge variant={user.isActive ? "lavender" : "rose"} dot>
                          {user.isActive ? "Active" : "Disabled"}
                        </Badge>
                      </TableCell>
                      <TableCell className="font-mono text-[11px] text-[#A88EAF]">
                        {user.lastLoginAt ? formatTimestamp(user.lastLoginAt) : "Never"}
                      </TableCell>
                      <TableCell className="text-right">
                        <Button
                          variant={user.isActive ? "destructive" : "secondary"}
                          size="xs"
                          disabled={busy || isSelf}
                          onClick={() =>
                            void handleUpdateUser(user, { isActive: !user.isActive })
                          }
                        >
                          {user.isActive ? "Deactivate" : "Reactivate"}
                        </Button>
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          </div>
        </div>

        <div className="lg:col-span-4 border border-[#332437] bg-[#18131E] p-5 space-y-4">
          <div className="flex items-center justify-between border-b border-[#2D2132] pb-3">
            <div>
              <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                Provision Account
              </div>
              <h4 className="mt-1 font-serif text-[20px] text-[#E9E1E8]">
                Create Operator
              </h4>
            </div>
            <UserPlus className="h-4 w-4 text-[#A88EAF]" />
          </div>

          <form onSubmit={handleCreateUser} className="space-y-3.5">
            <div className="space-y-1">
              <label className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Username
              </label>
              <Input
                value={username}
                onChange={(e) => setUsername(e.target.value)}
                placeholder="j.mercer"
                disabled={creatingUser}
              />
            </div>

            <div className="space-y-1">
              <label className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Display Name
              </label>
              <Input
                value={displayName}
                onChange={(e) => setDisplayName(e.target.value)}
                placeholder="Jordan Mercer"
                disabled={creatingUser}
              />
            </div>

            <div className="space-y-1">
              <label className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Initial Password (min 8 chars)
              </label>
              <Input
                type="password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                placeholder="Strong passphrase"
                disabled={creatingUser}
              />
            </div>

            <div className="space-y-1">
              <label className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]">
                Role
              </label>
              <Select
                value={role}
                onChange={(e) => setRole(e.target.value as UserRole)}
                disabled={creatingUser}
              >
                {ROLES.map((r) => (
                  <option key={r} value={r}>
                    {r}
                  </option>
                ))}
              </Select>
            </div>

            <Button type="submit" size="sm" className="w-full" disabled={creatingUser}>
              {creatingUser ? "Provisioning..." : "Create User"}
            </Button>
          </form>
        </div>
      </section>
    </div>
  );
}
