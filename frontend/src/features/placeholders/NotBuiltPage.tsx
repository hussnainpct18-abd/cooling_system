import { Construction } from 'lucide-react';
import { Badge } from '../../components/ui/Badge';
import { GlassPanel } from '../../components/ui/GlassPanel';

/**
 * Honest placeholder for screens whose data does not exist yet. No sample rows, no fake numbers:
 * it says what is missing and which part of the project adds it.
 */
export function NotBuiltPage({
  title,
  status,
  children,
}: {
  title: string;
  status: string;
  children: React.ReactNode;
}) {
  return (
    <div className="flex h-full items-center justify-center p-4">
      <GlassPanel strong className="fade-in max-w-lg p-7">
        <div className="flex items-center gap-3">
          <Construction size={24} className="text-accent" aria-hidden="true" />
          <h2 className="label-caps text-xl">{title}</h2>
        </div>
        <Badge tone="stale" className="mt-3">
          {status}
        </Badge>
        <div className="mt-4 flex flex-col gap-3 text-sm text-muted">{children}</div>
      </GlassPanel>
    </div>
  );
}

export function AlertsPage() {
  return (
    <NotBuiltPage title="Alerts" status="Needs backend · not built">
      <p>The API has no alerts yet: there is no alerts table, no rule engine and no /api/alerts endpoint.</p>
      <p>Part 2 adds them. Until then this screen stays empty rather than showing invented alerts.</p>
    </NotBuiltPage>
  );
}

export function RoomsPage() {
  return (
    <NotBuiltPage title="Rooms" status="Needs backend · not built">
      <p>
        The API has no storage rooms yet (no rooms table or /api/rooms endpoint), so there is nothing real to
        list.
      </p>
      <p>Part 2 adds rooms per location with their temperature limits.</p>
    </NotBuiltPage>
  );
}

export function WeatherPage() {
  return (
    <NotBuiltPage title="Weather" status="Coming in Part 2">
      <p>
        The data already exists (GET /api/weather/readings, GET /api/weather/fetch-runs). The table and
        run-history screens are planned for Part 2. The Overview already shows the latest weather per city.
      </p>
    </NotBuiltPage>
  );
}

export function AdminPage() {
  return (
    <NotBuiltPage title="Admin" status="Coming in Part 2">
      <p>
        Location management (POST/PUT/DELETE /api/locations, Administrator only) is planned for Part 2. Until
        then, use Swagger with an Administrator token. &quot;Fetch weather now&quot; is already on the
        Overview.
      </p>
    </NotBuiltPage>
  );
}
