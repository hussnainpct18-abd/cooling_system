import { Link } from 'react-router';
import { EmptyState } from '../../components/ui/EmptyState';
import { GlassPanel } from '../../components/ui/GlassPanel';

export function NotFoundPage() {
  return (
    <div className="flex h-full items-center justify-center p-4">
      <GlassPanel strong>
        <EmptyState
          title="Page not found"
          action={
            <Link
              to="/"
              className="inline-flex min-h-11 items-center rounded-full bg-accent px-4 text-sm font-semibold text-on-accent"
            >
              Back to Overview
            </Link>
          }
        >
          This address does not exist in ColdWatch.
        </EmptyState>
      </GlassPanel>
    </div>
  );
}
