import { screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { alertDetail } from '../../test/alertFixtures';
import { renderWithApp } from '../../test/render';
import { AlertDetailBody } from './AlertDetailPanel';

describe('AlertDetail', () => {
  it('explains why it fired from the snapshot alone', () => {
    renderWithApp(<AlertDetailBody detail={alertDetail()} />);
    const why = screen.getByRole('heading', { name: /why it fired/i }).parentElement as HTMLElement;

    expect(within(why).getByText('Outside 41°C is above the heat limit 34°C.')).toBeInTheDocument();
    expect(within(why).getByText('41.0 °C', { selector: 'strong' })).toBeInTheDocument();
    expect(within(why).getByText('34.0 °C', { selector: 'strong' })).toBeInTheDocument();
    expect(
      within(why).getByText(
        'Limit 34°C = room max -18°C + cooling capacity 52°C. Warning from 32°C (margin 2°C).',
      ),
    ).toBeInTheDocument();
    expect(within(why).getByText('HEAT_OBSERVED_ABOVE_LIMIT')).toBeInTheDocument();
  });

  it('lists the timeline oldest first, with System for the rule engine', () => {
    const detail = alertDetail({
      events: [
        { id: 1, type: 'Raised', atUtc: '2026-12-17T10:00:00Z', actorName: null, toSeverity: 'Warning' },
        {
          id: 2,
          type: 'Escalated',
          atUtc: '2026-12-17T11:00:00Z',
          actorName: null,
          fromSeverity: 'Warning',
          toSeverity: 'Critical',
        },
        {
          id: 3,
          type: 'Acknowledged',
          atUtc: '2026-12-17T11:05:00Z',
          actorName: 'Demo Room Operator 1',
          note: 'On it',
        },
      ],
    });
    renderWithApp(<AlertDetailBody detail={detail} />);

    const items = within(screen.getByRole('list', { name: 'Alert timeline' })).getAllByRole('listitem');
    expect(items).toHaveLength(3);
    expect(items[0]).toHaveTextContent(/Raised/);
    expect(items[0]).toHaveTextContent('System');
    expect(items[1]).toHaveTextContent(/Escalated/);
    expect(items[2]).toHaveTextContent('Demo Room Operator 1');
    expect(items[2]).toHaveTextContent('On it');
  });

  it('says the forecast did not come true when it resolved that way', () => {
    const detail = alertDetail(
      {
        events: [
          { id: 1, type: 'Raised', atUtc: '2026-12-17T10:00:00Z', actorName: null, toSeverity: 'Warning' },
          { id: 2, type: 'Resolved', atUtc: '2026-12-18T10:00:00Z', actorName: null },
        ],
      },
      {
        state: 'Resolved',
        severity: 'Warning',
        isForecast: true,
        expectedAtUtc: '2026-12-18T09:00:00Z',
        resolvedAtUtc: '2026-12-18T10:00:00Z',
        resolutionReason: 'ForecastDidNotOccur',
      },
    );
    renderWithApp(<AlertDetailBody detail={detail} />);

    expect(screen.getByText('The forecast did not come true.')).toBeInTheDocument();
    expect(screen.getByText(/Forecast alert · expected at 14:00 PKT/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /resolve/i })).not.toBeInTheDocument();
  });
});
