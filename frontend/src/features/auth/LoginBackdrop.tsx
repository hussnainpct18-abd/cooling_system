import { lazy, Suspense } from 'react';
import { usePreferences, useReducedMotion } from '../../lib/preferences';
import { hasWebGL } from '../../lib/webgl';

const GlobeView = lazy(() => import('../overview/GlobeView'));

/** Dimmed, slowly rotating globe behind the login form. Static image if WebGL is missing or motion is reduced. */
export function LoginBackdrop() {
  const reducedMotion = useReducedMotion();
  const { force2D } = usePreferences();
  if (!hasWebGL() || force2D) {
    return (
      <div
        aria-hidden="true"
        className="absolute inset-0 bg-cover bg-center opacity-25"
        style={{ backgroundImage: 'url(/textures/earth-blue-marble.jpg)' }}
      />
    );
  }
  return (
    <Suspense fallback={null}>
      <GlobeView ambient autoRotate={!reducedMotion} />
    </Suspense>
  );
}
