import { Suspense, type ReactNode } from 'react';
import { useLocation } from 'react-router';
import { ErrorBoundary } from '../ErrorBoundary';
import { Skeleton } from '../ui/Skeleton';

/**
 * Wrapper of every lazy-loaded page:
 * - Suspense: a glass skeleton while its JavaScript chunk downloads;
 * - ErrorBoundary: a crash (or a chunk that cannot be downloaded) shows an error box for THIS page only.
 *   It is keyed by the path, so going to another page clears the error.
 */
export function LazyPage({ children }: { children: ReactNode }) {
  const { pathname } = useLocation();
  return (
    <ErrorBoundary key={pathname}>
      <Suspense
        fallback={
          <div className="flex flex-col gap-3 p-3 md:p-5" aria-busy="true">
            <Skeleton className="h-12 w-80 rounded-full" />
            <Skeleton className="h-[60vh] rounded-panel" />
          </div>
        }
      >
        {children}
      </Suspense>
    </ErrorBoundary>
  );
}
