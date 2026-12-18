import { ShieldOff } from 'lucide-react';
import { Link } from 'react-router';
import { EmptyState } from '../../components/ui/EmptyState';
import { GlassPanel } from '../../components/ui/GlassPanel';

/** 403: the user is logged in but their role (or room assignment) does not allow this page. */
export function ForbiddenPage({ message }: { message?: string }) {
  return (
    <div className="flex h-full items-center justify-center p-4">
      <GlassPanel strong>
        <EmptyState
          icon={<ShieldOff size={28} aria-hidden="true" />}
          title="No access"
          action={
            <Link
              to="/"
              className="inline-flex min-h-11 items-center rounded-full bg-accent px-4 text-sm font-semibold text-on-accent"
            >
              Back to Overview
            </Link>
          }
        >
          {message ?? 'Your role does not allow this page. Ask an administrator if you need it.'}
        </EmptyState>
      </GlassPanel>
    </div>
  );
}
