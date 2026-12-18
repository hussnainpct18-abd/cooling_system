import { Component, type ErrorInfo, type ReactNode } from 'react';
import { ErrorState } from './ui/ErrorState';
import { GlassPanel } from './ui/GlassPanel';

/**
 * Catches a render error below it and shows an error box instead of a blank page.
 * Used twice: around the whole app (main.tsx) and around every lazy page (LazyPage), so one broken page
 * keeps the dock and top bar working. The error goes to the browser console only: no tokens or form
 * values are part of it.
 */
export class ErrorBoundary extends Component<
  { children: ReactNode; fullScreen?: boolean },
  { error: unknown }
> {
  state: { error: unknown } = { error: null };

  static getDerivedStateFromError(error: unknown) {
    return { error };
  }

  componentDidCatch(error: unknown, info: ErrorInfo) {
    console.error('Page crashed', error, info.componentStack);
  }

  render() {
    if (!this.state.error) return this.props.children;
    return (
      <div
        className={
          this.props.fullScreen
            ? 'flex min-h-screen items-center justify-center p-4'
            : 'flex h-full items-center justify-center p-4'
        }
      >
        <GlassPanel strong className="max-w-md">
          <ErrorState
            error={this.state.error}
            title="This page crashed"
            onRetry={() => window.location.reload()}
          />
        </GlassPanel>
      </div>
    );
  }
}
