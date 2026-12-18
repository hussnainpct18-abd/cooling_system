import { CloudOff, RotateCw } from 'lucide-react';
import { EmptyState } from '../../components/ui/EmptyState';
import { GlassButton } from '../../components/ui/GlassButton';
import { GlassPanel } from '../../components/ui/GlassPanel';

/** The browser cannot reach the API at all (it is stopped, or the network is down). */
export function ApiUnreachablePage() {
  return (
    <div className="flex h-full min-h-[60vh] items-center justify-center p-4">
      <GlassPanel strong className="max-w-md">
        <EmptyState
          icon={<CloudOff size={28} aria-hidden="true" />}
          title="Can't reach the server"
          action={
            <GlassButton
              icon={<RotateCw size={16} aria-hidden="true" />}
              onClick={() => window.location.reload()}
            >
              Try again
            </GlassButton>
          }
        >
          The ColdWatch API is not answering. Check that it is running (README, section 5 (see the README,
          &quot;Run it&quot;)quot;Getting started(see the README, &quot;Run it&quot;)quot;), then try again.
          Nothing you saved is lost: the data lives in the database.
        </EmptyState>
      </GlassPanel>
    </div>
  );
}
