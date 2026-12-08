import { useState, type FormEvent } from "react";
import { Lock, Loader2, ShieldAlert } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/form-controls";
import { apiClient } from "@/lib/api";
import { formatDatabaseLabel } from "@/lib/formatters";
import type { AuthUserDto, SystemStatusDto } from "@/types/api";

interface LoginViewProps {
  systemStatus: SystemStatusDto | null;
  apiReachable: boolean;
  onAuthenticated: (user: AuthUserDto) => void;
}

export function LoginView({
  systemStatus,
  apiReachable,
  onAuthenticated,
}: LoginViewProps) {
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (!username.trim() || !password) {
      setError("Enter both username and password.");
      return;
    }

    setSubmitting(true);
    setError(null);
    try {
      const user = await apiClient.login({
        username: username.trim(),
        password,
      });
      onAuthenticated(user);
    } catch (err) {
      setError(
        err instanceof Error ? err.message : "Unable to sign in with those credentials."
      );
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="min-h-screen bg-[#141018] text-[#E9E1E8] flex flex-col justify-between px-6 py-8">
      <header className="max-w-5xl w-full mx-auto flex items-center justify-between border-b border-[#2D2132] pb-4">
        <div className="flex items-center gap-3">
          <svg
            width="24"
            height="24"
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
          </svg>
          <div>
            <div className="font-serif text-[18px] leading-none text-[#E9E1E8]">
              EventHorizon
            </div>
            <div className="mt-1 font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
              Security Operations Console
            </div>
          </div>
        </div>

        <div className="flex items-center gap-2 font-mono text-[11px]">
          <span
            className={`h-1.5 w-1.5 rotate-45 ${
              apiReachable && systemStatus?.databaseConnected
                ? "bg-[#D8C8DC]"
                : apiReachable
                  ? "bg-[#D6A66F]"
                  : "bg-[#C47C82]"
            }`}
          />
          <span className="text-[#A88EAF]">
            {apiReachable && systemStatus
              ? `${formatDatabaseLabel(systemStatus.databaseProvider)} · Online`
              : "API Connecting"}
          </span>
        </div>
      </header>

      <main className="max-w-5xl w-full mx-auto my-12 grid grid-cols-1 lg:grid-cols-12 gap-10 items-center">
        <div className="lg:col-span-7 space-y-5">
          <div className="font-mono text-[10px] uppercase tracking-[0.2em] text-[#A88EAF]">
            // Operator Authentication
          </div>
          <h1 className="font-serif text-[40px] sm:text-[48px] leading-[1.06] text-[#E9E1E8] tracking-[-0.02em]">
            Correlate telemetry, investigate threats, govern response.
          </h1>
          <p className="text-sm text-[#A88EAF] max-w-xl leading-relaxed">
            EventHorizon enforces cookie-backed session authentication and role-based access
            control across telemetry ingestion, rule evaluation, scenario simulation, and
            alert investigation.
          </p>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-4 pt-4 border-t border-[#2D2132]">
            <div>
              <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#D8C8DC]">
                Admin
              </div>
              <p className="mt-1 text-xs text-[#A88EAF]">
                Users, detection rules, worker config, and full operations.
              </p>
            </div>
            <div>
              <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#D8C8DC]">
                SecurityAnalyst
              </div>
              <p className="mt-1 text-xs text-[#A88EAF]">
                Run scenarios, submit events, triage &amp; resolve alerts, author notes.
              </p>
            </div>
            <div>
              <div className="font-mono text-[10px] uppercase tracking-[0.14em] text-[#D8C8DC]">
                Viewer
              </div>
              <p className="mt-1 text-xs text-[#A88EAF]">
                Read-only observability into streams, alerts, rules, and attempts.
              </p>
            </div>
          </div>
        </div>

        <div className="lg:col-span-5">
          <div className="border border-[#332437] bg-[#18131E] p-7 space-y-6">
            <div className="flex items-center justify-between border-b border-[#2D2132] pb-4">
              <div>
                <div className="font-mono text-[10px] uppercase tracking-[0.16em] text-[#A88EAF]">
                  Session Sign In
                </div>
                <h2 className="mt-1 font-serif text-[24px] text-[#E9E1E8] leading-tight">
                  Access Console
                </h2>
              </div>
              <Lock className="h-4 w-4 text-[#A88EAF]" />
            </div>

            {error && (
              <div className="border border-[#C47C82]/45 bg-[#C47C82]/10 px-3.5 py-2.5 flex items-start gap-2.5 text-xs text-[#E9E1E8]">
                <ShieldAlert className="h-4 w-4 text-[#C47C82] shrink-0 mt-0.5" />
                <span>{error}</span>
              </div>
            )}

            <form onSubmit={handleSubmit} className="space-y-4">
              <div className="space-y-1.5">
                <label
                  htmlFor="login-username"
                  className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]"
                >
                  Username
                </label>
                <Input
                  id="login-username"
                  name="username"
                  autoComplete="username"
                  value={username}
                  onChange={(e) => setUsername(e.target.value)}
                  placeholder="Enter operator username"
                  disabled={submitting}
                  autoFocus
                />
              </div>

              <div className="space-y-1.5">
                <label
                  htmlFor="login-password"
                  className="block font-mono text-[10px] uppercase tracking-[0.14em] text-[#A88EAF]"
                >
                  Password
                </label>
                <Input
                  id="login-password"
                  name="password"
                  type="password"
                  autoComplete="current-password"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  placeholder="Enter password"
                  disabled={submitting}
                />
              </div>

              <Button type="submit" className="w-full" disabled={submitting}>
                {submitting ? (
                  <>
                    <Loader2 className="h-3.5 w-3.5 animate-spin" />
                    Authenticating...
                  </>
                ) : (
                  "Sign In to Console"
                )}
              </Button>
            </form>

            <div className="border-t border-[#2D2132] pt-4 text-[11px] text-[#A88EAF] leading-relaxed">
              Local development demo credentials are configured in{" "}
              <code className="font-mono text-[#D8C8DC]">
                src/EventHorizon.Api/appsettings.Development.json
              </code>{" "}
              under <code className="font-mono text-[#D8C8DC]">DemoAuth</code>.
            </div>
          </div>
        </div>
      </main>

      <footer className="max-w-5xl w-full mx-auto border-t border-[#2D2132] pt-4 flex flex-wrap items-center justify-between gap-2 font-mono text-[10px] uppercase tracking-[0.12em] text-[#A88EAF]/70">
        <span>EventHorizon Security Operations</span>
        <span>HttpOnly Cookie Auth · RBAC Enforced</span>
      </footer>
    </div>
  );
}
