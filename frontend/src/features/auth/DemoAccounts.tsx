/**
 * DEVELOPMENT ONLY helper listing the demo users that DemoDataSeeder creates (Seed:DemoData=true).
 * The password is not shown here: it is in appsettings.Development.json and the README. Rendered only when
 * import.meta.env.DEV, so Vite removes it from production builds.
 */
const DEMO_USERS = [
  { username: 'admin', role: 'Administrator' },
  { username: 'manager', role: 'Regional manager' },
  { username: 'operator1', role: 'Room operator' },
] as const;

export function DemoAccounts({ onPick }: { onPick: (username: string) => void }) {
  return (
    <div className="mt-6 rounded-control border border-dashed border-glass-border p-3">
      <p className="label-caps text-xs text-muted">Demo accounts · development only</p>
      <div className="mt-2 flex flex-wrap gap-2">
        {DEMO_USERS.map((u) => (
          <button
            key={u.username}
            type="button"
            onClick={() => onPick(u.username)}
            className="min-h-9 rounded-full bg-white/10 px-3 text-xs font-semibold hover:bg-white/15"
            title={u.role}
          >
            {u.username}
          </button>
        ))}
      </div>
      <p className="mt-2 text-xs text-muted">
        Password: see Seed:DemoPassword in appsettings.Development.json.
      </p>
    </div>
  );
}
