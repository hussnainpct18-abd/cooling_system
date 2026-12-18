import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { bananaConflict, bananas, conditions, milk, room, stock } from '../../test/roomFixtures';
import { renderWithApp } from '../../test/render';
import { server } from '../../test/server';
import { RecordMovementDialog } from './RecordMovementDialog';

/** The record-movement form against MSW answers shaped like the real API. */
function serve() {
  server.use(
    http.get('/api/products', () => HttpResponse.json([bananas, milk])),
    http.get('/api/rooms/1/stock', () => HttpResponse.json(stock(70))),
    http.get('/api/rooms/1/conditions', ({ request }) =>
      HttpResponse.json(
        new URL(request.url).searchParams.get('withProductId') === '3' ? bananaConflict : conditions(),
      ),
    ),
  );
}

function open(direction: 'In' | 'Out' = 'In') {
  return renderWithApp(
    <RecordMovementDialog
      room={room()}
      current={conditions()}
      open
      initialDirection={direction}
      onClose={() => {}}
    />,
  );
}

async function chooseProduct(name: RegExp) {
  const select = screen.getByLabelText('Product');
  const option = await within(select).findByRole('option', { name });
  await userEvent.selectOptions(select, option);
}

describe('RecordMovementDialog', () => {
  it('refuses an OUT larger than the stock before calling the API', async () => {
    serve();
    let posted = false;
    server.use(http.post('/api/rooms/1/stock-movements', () => ((posted = true), HttpResponse.json({}))));
    open('Out');

    await chooseProduct(/Milk \(70 litre in stock\)/);
    expect(screen.getByLabelText(/Quantity \(70 litre available\)/)).toBeInTheDocument();
    await userEvent.type(screen.getByLabelText(/^Quantity/), '80');
    await userEvent.click(screen.getByRole('button', { name: 'Record' }));

    expect(
      await screen.findByText('Only 70 litre in this room. Stock can never go below zero.'),
    ).toBeInTheDocument();
    expect(posted).toBe(false);
  });

  it('shows the server refusal (422) under the quantity', async () => {
    serve();
    server.use(
      http.post('/api/rooms/1/stock-movements', () =>
        HttpResponse.json(
          { title: 'Not allowed', status: 422, detail: 'Only 20 litre of Milk in room KHI-01.' },
          { status: 422 },
        ),
      ),
    );
    open('Out');

    await chooseProduct(/Milk/);
    await userEvent.type(screen.getByLabelText(/^Quantity/), '50');
    await userEvent.click(screen.getByRole('button', { name: 'Record' }));

    expect(await screen.findByText('Only 20 litre of Milk in room KHI-01.')).toBeInTheDocument();
  });

  it('previews a conflict for IN, then sends the movement and confirms with a toast', async () => {
    serve();
    let body: unknown;
    server.use(
      http.post('/api/rooms/1/stock-movements', async ({ request }) => {
        body = await request.json();
        return HttpResponse.json(
          {
            movement: {
              id: 9,
              roomId: 1,
              productId: 3,
              productName: 'Bananas',
              unit: 'kg',
              direction: 'In',
              quantity: 12,
              reference: 'DN-7',
              occurredAtUtc: '2026-12-17T16:20:00Z',
              recordedByUserId: 2,
              recordedByName: 'Demo Room Operator 1',
            },
            quantityAfter: 12,
          },
          { status: 201 },
        );
      }),
    );
    open('In');

    await chooseProduct(/Bananas \(kg\)/);
    expect(await screen.findByText('This creates a conflict')).toBeInTheDocument();
    expect(
      screen.getByText('Bananas needs 13..15°C, but the room requirement is 2..8°C.'),
    ).toBeInTheDocument();

    await userEvent.type(screen.getByLabelText(/^Quantity/), '12');
    await userEvent.type(screen.getByLabelText(/Reference/), 'DN-7');
    await userEvent.click(screen.getByRole('button', { name: 'Record anyway' }));

    await waitFor(() =>
      expect(body).toEqual({ productId: 3, direction: 'In', quantity: 12, reference: 'DN-7' }),
    );
    expect(await screen.findByText('Recorded 12 kg Bananas in')).toBeInTheDocument();
  });

  it('asks "Discard changes?" before closing a form with input', async () => {
    serve();
    open('In');
    await userEvent.type(screen.getByLabelText(/^Quantity/), '3');
    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }));
    expect(screen.getByText('Discard changes?')).toBeInTheDocument();
  });
});
