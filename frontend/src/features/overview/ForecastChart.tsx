import {
  Area,
  CartesianGrid,
  ComposedChart,
  Line,
  ReferenceLine,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import type { WeatherReading } from '../../api/types';
import { formatLocal } from '../../lib/time';

/**
 * Next 48 h: temperature as a filled area (left axis, °C) and humidity as a line (right axis, %).
 * Times on the axis are the city's local time. A table version follows for screen readers.
 * `heatLimitC` (optional) draws the lowest room heat limit of the city as a dashed line.
 */
export default function ForecastChart({
  readings,
  timeZone,
  heatLimitC,
}: {
  readings: WeatherReading[];
  timeZone: string;
  heatLimitC?: number;
}) {
  const data = readings.map((r) => ({
    t: new Date(r.validAtUtc).getTime(),
    temperature: r.temperatureC,
    humidity: r.humidityPct,
  }));

  return (
    <figure>
      <figcaption className="label-caps mb-2 flex justify-between text-xs text-muted">
        <span>Next 48 h · local time</span>
        <span className="flex gap-3">
          <span className="flex items-center gap-1">
            <span className="h-2 w-3 rounded-sm bg-[#F97316]" aria-hidden="true" /> Temp °C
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
            <defs>
              <linearGradient id="tempFill" x1="0" y1="0" x2="0" y2="1">
                <stop offset="0%" stopColor="#F97316" stopOpacity={0.45} />
                <stop offset="100%" stopColor="#F97316" stopOpacity={0.02} />
              </linearGradient>
            </defs>
            <CartesianGrid stroke="rgba(255,255,255,0.06)" vertical={false} />
            <XAxis
              dataKey="t"
              type="number"
              scale="time"
              domain={['dataMin', 'dataMax']}
              tickFormatter={(t: number) => formatLocal(new Date(t), timeZone)}
              tick={{ fill: 'rgba(244,244,241,0.7)', fontSize: 12 }}
              tickLine={false}
              axisLine={false}
              minTickGap={40}
            />
            <YAxis
              yAxisId="temp"
              tick={{ fill: 'rgba(244,244,241,0.7)', fontSize: 12 }}
              tickLine={false}
              axisLine={false}
              unit="°"
            />
            <YAxis
              yAxisId="hum"
              orientation="right"
              domain={[0, 100]}
              tick={{ fill: 'rgba(244,244,241,0.7)', fontSize: 12 }}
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
              labelFormatter={(t) => formatLocal(new Date(Number(t)), timeZone)}
              formatter={(value, name) =>
                name === 'temperature'
                  ? [`${Number(value).toFixed(1)} °C`, 'Temperature']
                  : [`${Math.round(Number(value))}%`, 'Humidity']
              }
            />
            {heatLimitC !== undefined && (
              <ReferenceLine
                yAxisId="temp"
                y={heatLimitC}
                stroke="#FF5A4E"
                strokeDasharray="6 4"
                ifOverflow="extendDomain"
                label={{
                  value: `Room heat limit ${heatLimitC}°`,
                  fill: '#FF5A4E',
                  fontSize: 11,
                  position: 'insideTopLeft',
                }}
              />
            )}
            <Area
              yAxisId="temp"
              type="monotone"
              dataKey="temperature"
              stroke="#F97316"
              strokeWidth={2}
              fill="url(#tempFill)"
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
      {heatLimitC !== undefined && (
        <p className="mt-1 text-xs text-muted">
          Dashed line: the lowest heat limit of this city&apos;s rooms ({heatLimitC} °C outside).
        </p>
      )}
      <details className="mt-2 text-sm">
        <summary className="cursor-pointer text-muted">Show as table</summary>
        <table className="num mt-2 w-full text-left">
          <thead className="text-xs uppercase text-muted">
            <tr>
              <th className="py-1 font-semibold">Local time</th>
              <th className="py-1 font-semibold">Temp</th>
              <th className="py-1 font-semibold">Humidity</th>
            </tr>
          </thead>
          <tbody>
            {readings.map((r) => (
              <tr key={r.id} className="border-t border-glass-border">
                <td className="py-1">{formatLocal(r.validAtUtc, timeZone)}</td>
                <td className="py-1">{r.temperatureC.toFixed(1)} °C</td>
                <td className="py-1">{Math.round(r.humidityPct)}%</td>
              </tr>
            ))}
          </tbody>
        </table>
      </details>
    </figure>
  );
}
