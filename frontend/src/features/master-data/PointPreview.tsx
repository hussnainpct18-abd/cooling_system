/**
 * A tiny map preview of a latitude/longitude: an equirectangular grid (every 30°) with the equator,
 * the prime meridian and a dot at the point. No map data is drawn, so nothing here is invented.
 */
export function PointPreview({ latitude, longitude }: { latitude: number; longitude: number }) {
  const valid =
    Number.isFinite(latitude) &&
    Number.isFinite(longitude) &&
    Math.abs(latitude) <= 90 &&
    Math.abs(longitude) <= 180;
  const x = ((longitude + 180) / 360) * 360;
  const y = ((90 - latitude) / 180) * 180;
  return (
    <figure className="flex flex-col gap-1">
      <svg
        viewBox="0 0 360 180"
        className="w-full rounded-control border border-glass-border bg-black/40"
        role="img"
        aria-label={valid ? `Point at latitude ${latitude}, longitude ${longitude}` : 'No valid point yet'}
      >
        {Array.from({ length: 11 }, (_, i) => (
          <line
            key={`v${i}`}
            x1={(i + 1) * 30}
            y1={0}
            x2={(i + 1) * 30}
            y2={180}
            stroke="rgba(255,255,255,0.08)"
          />
        ))}
        {Array.from({ length: 5 }, (_, i) => (
          <line
            key={`h${i}`}
            x1={0}
            y1={(i + 1) * 30}
            x2={360}
            y2={(i + 1) * 30}
            stroke="rgba(255,255,255,0.08)"
          />
        ))}
        <line x1={0} y1={90} x2={360} y2={90} stroke="rgba(255,255,255,0.25)" />
        <line x1={180} y1={0} x2={180} y2={180} stroke="rgba(255,255,255,0.25)" />
        {valid && (
          <>
            <circle cx={x} cy={y} r={9} fill="rgba(247,201,72,0.25)" />
            <circle cx={x} cy={y} r={3.5} fill="#F7C948" />
          </>
        )}
      </svg>
      <figcaption className="text-xs text-muted">
        Grid every 30°. Thicker lines: equator and 0° meridian.
      </figcaption>
    </figure>
  );
}
