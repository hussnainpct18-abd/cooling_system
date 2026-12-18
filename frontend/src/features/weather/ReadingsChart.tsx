import { CartesianGrid, ComposedChart, Line, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import type { WeatherReading } from '../../api/types';
import { formatDateTimeLocal } from '../../lib/time';

/**
 * Temperature (left axis) and humidity (right axis) over valid_at for the readings on screen
 * (one point per hour).
 * Default export so the Readings page can lazy-load Recharts.
 */
export default function ReadingsChart({
  readings,
  timeZone,
}: {
  readings: WeatherReading[];
  timeZone: string;
}) {
  // Several fetch runs can store a value for the same hour. Plot one point per hour:
  // the most recently fetched one (the same choice the API makes for "latest").
  const newestByHour = new Map<number, WeatherReading>();
  for (const r of readings) {
    const t = Date.parse(r.validAtUtc);
    const kept = newestByHour.get(t);
    if (!kept || Date.parse(r.fetchedAtUtc) > Date.parse(kept.fetchedAtUtc)) newestByHour.set(t, r);
  }
  const data = [...newestByHour.entries()]
    .sort(([a], [b]) => a - b)
    .map(([t, r]) => ({ t, temperature: r.temperatureC, humidity: r.humidityPct }));
  const tick = { fill: 'rgba(244,244,241,0.7)', fontSize: 12 };

  return (
    <figure>
      <figcaption className="label-caps mb-2 flex justify-between text-xs text-muted">
        <span>Readings on this page · local time</span>
        <span className="flex gap-3">
          <span className="flex items-center gap-1">
            <span className="h-0.5 w-3 bg-[#F97316]" aria-hidden="true" /> Temp °C
          </span>
          <span className="flex items-center gap-1">
            <span className="h-0.5 w-3 bg-[#5EEAD4]" aria-hidden="true" /> Humidity %
          </span>
        </span>
      </figcaption>
      <div className="h-56" aria-hidden="true">
        <ResponsiveContainer width="100%" height="100%">
          <ComposedChart
            accessibilityLayer={false}
            data={data}
            margin={{ top: 8, right: 0, bottom: 0, left: -18 }}
          >
            <CartesianGrid stroke="rgba(255,255,255,0.06)" vertical={false} />
            <XAxis
              dataKey="t"
              type="number"
              scale="time"
              domain={['dataMin', 'dataMax']}
              tickFormatter={(t: number) => formatDateTimeLocal(new Date(t), timeZone)}
              tick={tick}
              tickLine={false}
              axisLine={false}
              minTickGap={60}
            />
            <YAxis yAxisId="temp" tick={tick} tickLine={false} axisLine={false} unit="°" />
            <YAxis
              yAxisId="hum"
              orientation="right"
              domain={[0, 100]}
              tick={tick}
              tickLine={false}
              axisLine={false}
              unit="%"
              width={40}
            />
            <Tooltip
              contentStyle={{
                background: 'rgba(22,24,29,0.92)',
                border: '1px solid rgba(255,255,255,0.09)',
                borderRadius: 14,
                color: '#F4F4F1',
              }}
              labelFormatter={(t) => formatDateTimeLocal(new Date(Number(t)), timeZone)}
              formatter={(value, name) =>
                name === 'temperature'
                  ? [`${Number(value).toFixed(1)} °C`, 'Temperature']
                  : [`${Math.round(Number(value))}%`, 'Humidity']
              }
            />
            <Line
              yAxisId="temp"
              type="monotone"
              dataKey="temperature"
              stroke="#F97316"
              strokeWidth={2}
              dot={false}
              isAnimationActive={false}
            />
            <Line
              yAxisId="hum"
              type="monotone"
              dataKey="humidity"
              stroke="#5EEAD4"
              strokeWidth={1.5}
              dot={false}
              isAnimationActive={false}
            />
          </ComposedChart>
        </ResponsiveContainer>
      </div>
    </figure>
  );
}
