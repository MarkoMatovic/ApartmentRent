import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { ApartmentDto } from '../../shared/types/apartment';

const api = vi.hoisted(() => ({ getAll: vi.fn() }));
vi.mock('../../shared/api/apartments', () => ({ apartmentsApi: api }));
vi.mock('react-i18next', () => ({ useTranslation: () => ({ t: (key: string) => key }) }));

import RoomsOffered from './RoomsOffered';

const room = (over: Partial<ApartmentDto>): ApartmentDto => ({
  apartmentId: 5, title: 'Stan na Vračaru', city: 'Beograd', rent: 600, address: 'Ulica 1',
  isLookingForRoommate: true, ...over,
} as ApartmentDto);

const Where = () => <div data-testid="where">{useLocation().pathname}</div>;

const show = (city?: string) => render(
  <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
    <MemoryRouter initialEntries={['/roommates']}>
      <Routes>
        <Route path="/roommates" element={<RoomsOffered city={city} />} />
        <Route path="*" element={<Where />} />
      </Routes>
    </MemoryRouter>
  </QueryClientProvider>,
);

beforeEach(() => api.getAll.mockReset());

describe('RoomsOffered', () => {
  it('shows apartments in the city where somebody is looking for a roommate, and who', async () => {
    api.getAll.mockResolvedValue({ items: [
      room({ apartmentId: 5, roommateSoughtByTenant: true }),
      room({ apartmentId: 6, title: 'Stan na Dorćolu', roommateSoughtByTenant: false }),
    ] });
    show(' Beograd ');

    expect(await screen.findByText('Stan na Vračaru')).toBeInTheDocument();
    expect(api.getAll).toHaveBeenCalledWith(expect.objectContaining({ isLookingForRoommate: true, city: 'Beograd' }));
    expect(screen.getByText('roomsOfferedByTenant')).toBeInTheDocument();
    expect(screen.getByText('roomsOfferedByLandlord')).toBeInTheDocument();

    fireEvent.click(screen.getByText('Stan na Vračaru'));
    expect(screen.getByTestId('where')).toHaveTextContent('/apartments/5');
  });

  it('is left out when nobody is looking', async () => {
    api.getAll.mockResolvedValue({ items: [] });
    const { container } = show();

    await waitFor(() => expect(api.getAll).toHaveBeenCalledWith(expect.objectContaining({ city: undefined })));
    expect(container).toBeEmptyDOMElement();
  });
});
