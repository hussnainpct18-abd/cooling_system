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
