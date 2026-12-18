import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { delay, http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { CONFLICT_MESSAGE } from '../../api/queries/alertDetail';
import { alertDetail } from '../../test/alertFixtures';
import { renderWithApp } from '../../test/render';
import { server } from '../../test/server';
import { AlertDetailPanel } from './AlertDetailPanel';

/** The detail panel with its Acknowledge / Resolve dialogs, against MSW answers shaped like the real API. */
function serveDetail(detail = alertDetail()) {
  server.use(http.get('/api/alerts/10', () => HttpResponse.json(detail)));
}

const header = () => screen.getByRole('article').querySelector('header') as HTMLElement;

describe('Resolve', () => {
  it('is hidden for a RoomOperator', async () => {
    serveDetail();
    renderWithApp(<AlertDetailPanel alertId={10} />, { role: 'RoomOperator' });
    expect(await screen.findByRole('button', { name: /acknowledge/i })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /resolve/i })).not.toBeInTheDocument();
  });

  it('requires a note before calling the API', async () => {
    serveDetail();
    let called = false;
    server.use(http.post('/api/alerts/10/resolve', () => ((called = true), HttpResponse.json({}))));
    renderWithApp(<AlertDetailPanel alertId={10} />, { role: 'RegionalManager' });

    await userEvent.click(await screen.findByRole('button', { name: /resolve/i }));
    const dialog = screen.getByRole('dialog');
    await userEvent.click(within(dialog).getByRole('button', { name: 'Resolve' }));

    expect(await within(dialog).findByText('A note is required to resolve an alert.')).toBeInTheDocument();
    expect(called).toBe(false);
  });

  it('shows the new state at once, then rolls back and explains a 409', async () => {
    serveDetail();
    server.use(
      http.post('/api/alerts/10/resolve', async () => {
        await delay(50);
        return HttpResponse.json(
          { title: 'Conflict', status: 409, detail: 'This alert is already resolved.' },
          { status: 409 },
        );
      }),
    );
    renderWithApp(<AlertDetailPanel alertId={10} />, { role: 'RegionalManager' });

    await userEvent.click(await screen.findByRole('button', { name: /resolve/i }));
    await userEvent.type(screen.getByLabelText(/what was done/i), 'Door seal replaced');
    await userEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Resolve' }));

    // Optimistic: the badge says Resolved before the server answers.
    expect(within(header()).getByText('Resolved')).toBeInTheDocument();
    // 409: rolled back to Open and the user is told why.
    expect(await screen.findByText(CONFLICT_MESSAGE)).toBeInTheDocument();
    expect(within(header()).getByText('Open')).toBeInTheDocument();
  });

  it('rolls back on 403 and closes the dialog', async () => {
    serveDetail();
    server.use(
      http.post('/api/alerts/10/resolve', () =>
        HttpResponse.json({ title: 'Forbidden', status: 403 }, { status: 403 }),
      ),
    );
    renderWithApp(<AlertDetailPanel alertId={10} />, { role: 'RegionalManager' });

    await userEvent.click(await screen.findByRole('button', { name: /resolve/i }));
    await userEvent.type(screen.getByLabelText(/what was done/i), 'Checked');
    await userEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Resolve' }));

    expect(await screen.findByText("You don't have permission for this")).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(within(header()).getByText('Open')).toBeInTheDocument();
  });
});

describe('Acknowledge', () => {
  it('updates optimistically, then keeps the server answer', async () => {
    serveDetail();
    let body: unknown;
    server.use(
      http.post('/api/alerts/10/acknowledge', async ({ request }) => {
        body = await request.json();
        await delay(50);
        return HttpResponse.json(
          alertDetail(
            {
              events: [
                {
                  id: 1,
                  type: 'Raised',
                  atUtc: '2026-12-17T15:20:00Z',
                  actorName: null,
                  toSeverity: 'Critical',
                },
                {
                  id: 2,
                  type: 'Acknowledged',
                  atUtc: '2026-12-17T15:21:00Z',
                  actorName: 'Demo Room Operator 1',
                  note: 'On it',
                },
              ],
            },
            { state: 'Acknowledged', version: 2 },
          ),
        );
      }),
    );
    renderWithApp(<AlertDetailPanel alertId={10} />, { role: 'RoomOperator' });

    await userEvent.click(await screen.findByRole('button', { name: /acknowledge/i }));
    await userEvent.type(screen.getByLabelText(/note/i), 'On it');
    await userEvent.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Acknowledge' }));

    // Optimistic badge and a provisional timeline entry.
    expect(within(header()).getByText('Acknowledged')).toBeInTheDocument();
    expect(screen.getByText('Saving…')).toBeInTheDocument();

    expect(await screen.findByText('Alert acknowledged')).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByText('Saving…')).not.toBeInTheDocument());
    expect(within(header()).getByText('Acknowledged')).toBeInTheDocument();
    expect(body).toEqual({ note: 'On it', expectedVersion: 1 });
  });
});
