import { act, renderHook } from '@testing-library/react';
import type { ReactNode } from 'react';
import { MemoryRouter, useLocation } from 'react-router';
import { describe, expect, it } from 'vitest';
import { useUrlState } from './useUrlState';

const DEFAULTS = { state: ['Open', 'Acknowledged'], city: '', page: '1' };

function setup(initial = '/alerts') {
  const wrapper = ({ children }: { children: ReactNode }) => (
    <MemoryRouter initialEntries={[initial]}>{children}</MemoryRouter>
  );
  return renderHook(
    () => {
      const [values, set] = useUrlState(DEFAULTS);
      return { values, set, search: useLocation().search };
    },
    { wrapper },
  );
}

describe('useUrlState', () => {
  it('uses the defaults when the URL has nothing', () => {
    const { result } = setup();
    expect(result.current.values).toEqual(DEFAULTS);
    expect(result.current.search).toBe('');
  });

  it('reads repeated keys as a list and single keys as strings', () => {
    const { result } = setup('/alerts?state=Resolved&state=Open&city=1');
    expect(result.current.values.state).toEqual(['Resolved', 'Open']);
    expect(result.current.values.city).toBe('1');
    expect(result.current.values.page).toBe('1');
  });

  it('writes changes to the URL and leaves defaults out', () => {
    const { result } = setup();
    act(() => result.current.set({ city: '2', page: '3' }));
    expect(result.current.search).toBe('?city=2&page=3');
    act(() => result.current.set({ page: '1' }));
    expect(result.current.search).toBe('?city=2');
  });

  it('keeps a list the user emptied on purpose (not the default)', () => {
    const { result } = setup();
    act(() => result.current.set({ state: [] }));
    expect(result.current.search).toBe('?state=');
    expect(result.current.values.state).toEqual([]);
  });
});
