import { screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { Route, Routes } from 'react-router';
import { describe, expect, it } from 'vitest';
import type { FetchRunPage, FetchRunSummary } from '../../api/types';
import { runsRefetchInterval, RUNNING_REFRESH_MS } from '../../api/queries/fetchRuns';
import { renderWithApp } from '../../test/render';
import { server } from '../../test/server';
import { FetchRunsPage } from './FetchRunsPage';
import { WeatherLayout } from './WeatherLayout';

function renderWeather(role: 'Administrator' | 'RegionalManager') {
  renderWithApp(
    <Routes>
      <Route path="/weather" element={<WeatherLayout />}>
        <Route index element={<p>Cities</p>} />
      </Route>
    </Routes>,
    { role, path: '/weather' },
  );
}

describe('Simulate tab', () => {
  it('is shown to an Administrator when the demo tool is on', async () => {
    server.use(http.get('/api/demo/status', () => HttpResponse.json({ enabled: true })));
    renderWeather('Administrator');
    expect(await screen.findByRole('tab', { name: 'Simulate' })).toBeInTheDocument();
  });

  it('is hidden when the API answers 404 (demo off)', async () => {
    let asked = false;
    server.use(
      http.get('/api/demo/status', () => {
        asked = true;
        return HttpResponse.json({ title: 'Not Found', status: 404 }, { status: 404 });
      }),
    );
    renderWeather('Administrator');
    expect(await screen.findByRole('tab', { name: 'Cities' })).toBeInTheDocument();
    await new Promise((r) => setTimeout(r, 50));
    expect(asked).toBe(true);
    expect(screen.queryByRole('tab', { name: 'Simulate' })).not.toBeInTheDocument();
  });

  it('is hidden for a non-admin (who never asks for the demo status)', async () => {
    renderWeather('RegionalManager'); // no handler: a request would fail the test (onUnhandledRequest: error)
    expect(await screen.findByRole('tab', { name: 'Evaluations' })).toBeInTheDocument();
    expect(screen.queryByRole('tab', { name: 'Simulate' })).not.toBeInTheDocument();
  });
});

const run = (overrides: Partial<FetchRunSummary>): FetchRunSummary => ({
  runId: 1,
  triggerType: 'Scheduled',
  status: 'Succeeded',
  startedAtUtc: '2026-12-17T15:00:00Z',
  finishedAtUtc: '2026-12-17T15:00:02Z',
  locationsTotal: 4,
  locationsSucceeded: 4,
  locationsFailed: 0,
  readingsStored: 232,
  errorSummary: null,
  ...overrides,
});

const runPage = (items: FetchRunSummary[]): FetchRunPage => ({
  items,
  page: 1,
  pageSize: 25,
  totalCount: items.length,
  totalPages: 1,
});

describe('Fetch runs', () => {
  it('shows a status badge with text for every run', async () => {
    server.use(
      http.get('/api/locations', () => HttpResponse.json([])),
      http.get('/api/weather/fetch-runs', () =>
        HttpResponse.json(
          runPage([
            run({ runId: 3, status: 'Running', finishedAtUtc: null }),
            run({ runId: 2, status: 'PartialFailure', locationsSucceeded: 3, locationsFailed: 1 }),
            run({ runId: 1, status: 'Failed', triggerType: 'Manual' }),
          ]),
        ),
      ),
    );
    renderWithApp(<FetchRunsPage />, { path: '/weather/runs' });

    expect(await screen.findByText('#3')).toBeInTheDocument();
    expect(screen.getByText('Running')).toBeInTheDocument();
    expect(screen.getByText('Partial failure')).toBeInTheDocument();
    expect(screen.getByText('Failed')).toBeInTheDocument();
  });

  it('polls every 10 s only while a run is Running', () => {
    expect(runsRefetchInterval(runPage([run({ status: 'Running' })]))).toBe(RUNNING_REFRESH_MS);
    expect(RUNNING_REFRESH_MS).toBe(10_000);
    expect(runsRefetchInterval(runPage([run({ status: 'Succeeded' })]))).toBe(false);
    expect(runsRefetchInterval(undefined)).toBe(false);
  });
});
