import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';

const api = vi.hoisted(() => ({ getAll: vi.fn(), getByUserId: vi.fn() }));

vi.mock('../shared/context/AuthContext', () => ({ useAuth: () => ({ user: null, isAuthenticated: false }) }));
vi.mock('../shared/api/roommates', () => ({ roommatesApi: api }));
vi.mock('../shared/api/analytics', () => ({
  mlApi: { getRoommateMatches: vi.fn().mockResolvedValue([]) },
  analyticsApi: { trackEvent: vi.fn() },
}));
vi.mock('../components/Roommate/RoommateCard', () => ({ default: () => null }));
vi.mock('react-i18next', () => ({ useTranslation: () => ({ t: (key: string) => key }) }));

import RoommateListPage from './RoommateListPage';

const open = (url: string) => render(
  <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
    <MemoryRouter initialEntries={[url]}><RoommateListPage /></MemoryRouter>
  </QueryClientProvider>,
);

beforeEach(() => {
  api.getAll.mockReset().mockResolvedValue([]);
});

describe('RoommateListPage - opened from a listing', () => {
  it('shows only the people interested in that apartment, and says so', async () => {
    open('/roommates?apartmentId=5');

    await waitFor(() => expect(api.getAll).toHaveBeenCalledWith(expect.objectContaining({ apartmentId: 5 })));
    expect(screen.getByText('interestedInApartment')).toBeInTheDocument();
  });

  it('shows everyone again after "Show everyone"', async () => {
    open('/roommates?apartmentId=5');
    await screen.findByText('interestedInApartment');

    fireEvent.click(screen.getByRole('button', { name: 'showEveryone' }));

    await waitFor(() => expect(api.getAll).toHaveBeenLastCalledWith(expect.objectContaining({ apartmentId: undefined })));
    expect(screen.queryByText('interestedInApartment')).not.toBeInTheDocument();
  });

  it('opened without an apartment, shows everyone', async () => {
    open('/roommates?location=Beograd');

    await waitFor(() => expect(api.getAll).toHaveBeenCalledWith(expect.objectContaining({ location: 'Beograd', apartmentId: undefined })));
    expect(screen.queryByText('interestedInApartment')).not.toBeInTheDocument();
  });
});
