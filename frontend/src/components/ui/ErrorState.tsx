import { CloudOff, RotateCw, TriangleAlert } from 'lucide-react';
import { isApiError } from '../../api/errors';
import { cn } from '../../lib/cn';
import { GlassButton } from './GlassButton';

/** Error box with the server's message, the reference id and a Retry button. */
export function ErrorState({
  error,
  onRetry,
  title,
  className,
}: {
  error: unknown;
  onRetry?: () => void;
  title?: string;
  className?: string;
}) {
  const offline = isApiError(error) && (error.kind === 'network' || error.kind === 'timeout');
  const heading = title ?? (offline ? "Can't reach the server" : 'Could not load this');
  const message = isApiError(error) ? error.userMessage : 'Unexpected error.';
  const reference = isApiError(error) ? error.correlationId : undefined;

  return (
    <div role="alert" className={cn('flex flex-col items-center gap-2 p-6 text-center', className)}>
      <span className={offline ? 'text-stale' : 'text-critical'} aria-hidden="true">
        {offline ? <CloudOff size={28} /> : <TriangleAlert size={28} />}
      </span>
      <p className="text-base font-semibold">{heading}</p>
      <p className="max-w-sm text-sm text-muted">{message}</p>
      {reference && <p className="num text-xs text-muted">Reference: {reference}</p>}
      {onRetry && (
        <GlassButton className="mt-2" icon={<RotateCw size={16} aria-hidden="true" />} onClick={onRetry}>
          Retry
        </GlassButton>
      )}
    </div>
  );
}
