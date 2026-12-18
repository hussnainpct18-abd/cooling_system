import { isRouteErrorResponse, useRouteError } from 'react-router';
import { isApiError } from '../../api/errors';
import { ErrorState } from '../../components/ui/ErrorState';
import { GlassPanel } from '../../components/ui/GlassPanel';
import { ApiUnreachablePage } from './ApiUnreachablePage';

/** Last-resort screen when a page throws while rendering (instead of a blank white page). */
export function RouteErrorPage() {
  const error = useRouteError();
  if (isApiError(error) && (error.kind === 'network' || error.kind === 'timeout'))
    return <ApiUnreachablePage />;
  const message = isRouteErrorResponse(error) ? `${error.status} ${error.statusText}` : undefined;
  return (
    <div className="flex h-full items-center justify-center p-4">
      <GlassPanel strong className="max-w-md">
        <ErrorState
          error={error}
          title={message ?? 'This page crashed'}
          onRetry={() => window.location.reload()}
        />
      </GlassPanel>
    </div>
  );
}
