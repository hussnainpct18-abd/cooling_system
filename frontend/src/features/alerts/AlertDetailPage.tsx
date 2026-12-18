import { ArrowLeft } from 'lucide-react';
import { Link, useParams } from 'react-router';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { NotFoundPage } from '../placeholders/NotFoundPage';
import { AlertDetailPanel } from './AlertDetailPanel';

/** /alerts/:id: works as a direct link (from a toast, a shared link, or after a refresh). */
export function AlertDetailPage() {
  const { id } = useParams();
  const alertId = Number(id);
  if (!Number.isInteger(alertId) || alertId <= 0) return <NotFoundPage />;

  return (
    <div className="h-full overflow-y-auto px-3 pb-6 pt-3 md:px-5">
      <div className="mx-auto flex max-w-4xl flex-col gap-3">
        <Link
          to="/alerts"
          className="inline-flex min-h-11 items-center gap-2 self-start text-sm text-muted hover:text-text print:hidden"
        >
          <ArrowLeft size={16} aria-hidden="true" /> All alerts
        </Link>
        <GlassPanel strong className="p-5 md:p-6">
          <AlertDetailPanel alertId={alertId} />
        </GlassPanel>
      </div>
    </div>
  );
}
