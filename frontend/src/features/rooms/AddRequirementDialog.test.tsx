import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { room } from '../../test/roomFixtures';
import { renderWithApp } from '../../test/render';
import { server } from '../../test/server';
import { AddRequirementDialog } from './AddRequirementDialog';

describe('AddRequirementDialog', () => {
  it('checks min < max before calling the API', async () => {
    renderWithApp(<AddRequirementDialog room={room()} current={undefined} open onClose={() => {}} />, {
      role: 'Administrator',
    });
    const dialog = screen.getByRole('dialog');
    await userEvent.type(within(dialog).getByLabelText('Min temperature (°C)'), '9');
    await userEvent.type(within(dialog).getByLabelText('Max temperature (°C)'), '7');
    await userEvent.type(within(dialog).getByLabelText('Max humidity (%)'), '85');
    await userEvent.click(within(dialog).getByRole('button', { name: 'Add requirement' }));
    expect(
      await within(dialog).findByText('Max temperature must be above min temperature.'),
    ).toBeInTheDocument();
  });

  it('shows a 409 (same start time) as the form message and keeps the dialog open', async () => {
    server.use(
      http.post('/api/rooms/1/requirements', () =>
        HttpResponse.json(
          {
            title: 'Conflict',
            status: 409,
            detail: 'This room already has a requirement starting at exactly that time. Choose another time.',
          },
          { status: 409 },
        ),
      ),
    );
    renderWithApp(<AddRequirementDialog room={room()} current={undefined} open onClose={() => {}} />, {
      role: 'Administrator',
    });
    const dialog = screen.getByRole('dialog');
    await userEvent.type(within(dialog).getByLabelText('Min temperature (°C)'), '3');
    await userEvent.type(within(dialog).getByLabelText('Max temperature (°C)'), '7');
    await userEvent.type(within(dialog).getByLabelText('Max humidity (%)'), '85');
    await userEvent.click(within(dialog).getByRole('button', { name: 'Add requirement' }));
    expect(
      await within(dialog).findByText(/already has a requirement starting at exactly that time/),
    ).toBeInTheDocument();
  });
});
