import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { User } from '../../shared/types/user';
import type { RoommateWantedResult } from '../../shared/api/apartments';
import type { TenancyMember } from '../../shared/api/bills';

const session = vi.hoisted(() => ({ user: null as User | null }));
const api = vi.hoisted(() => ({ getRoommateWanted: vi.fn(), setRoommateWanted: vi.fn() }));

vi.mock('../../shared/context/AuthContext', () => ({
  useAuth: () => ({ user: session.user, isAuthenticated: session.user !== null }),
}));
vi.mock('../../shared/api/apartments', () => ({ apartmentsApi: api }));
vi.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string, values?: Record<string, unknown>) => (values ? `${key} ${JSON.stringify(values)}` : key),
  }),
}));

import TenancyRoommateWanted from './TenancyRoommateWanted';

const LANDLORD = 10;
const ANA = 20;
const MILOS = 21;

const person = (userId: number): User => ({
  userId, userGuid: `g${userId}`, firstName: 'X', lastName: 'Y', email: `${userId}@test.com`, isActive: true, tokenBalance: 0,
});
const members: TenancyMember[] = [
  { userId: ANA, name: 'Ana Anić', joinedDate: '2026-10-01' },
  { userId: MILOS, name: 'Miloš M', joinedDate: '2026-10-01' },
];
const state = (over: Partial<RoommateWantedResult> = {}): RoommateWantedResult => ({
  isLookingForRoommate: false, soughtByUserId: null, listingIsActive: true, ...over,
});

const Where = () => <div data-testid="where">{useLocation().pathname}</div>;

const show = (isLandlord = false) => render(
  <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
    <MemoryRouter initialEntries={['/bills/tenancy/1']}>
      <Routes>
        <Route path="/bills/tenancy/1" element={<TenancyRoommateWanted apartmentId={5} isLandlord={isLandlord} members={members} />} />
        <Route path="*" element={<Where />} />
      </Routes>
    </MemoryRouter>
  </QueryClientProvider>,
);

beforeEach(() => {
  session.user = person(ANA);
  api.getRoommateWanted.mockReset();
  api.setRoommateWanted.mockReset();
});

describe('TenancyRoommateWanted', () => {
  it('lets a tenant of a rented apartment put up a roommate post without the listing being published', async () => {
    api.getRoommateWanted.mockResolvedValue(state({ listingIsActive: false }));
    api.setRoommateWanted.mockResolvedValue(state({ isLookingForRoommate: true, soughtByUserId: ANA, listingIsActive: false }));
    show();

    fireEvent.click(await screen.findByRole('button', { name: 'roommateTurnOn' }));

    await waitFor(() => expect(api.setRoommateWanted).toHaveBeenCalledWith(5, true));
    expect(await screen.findByText('roommateOwnNotice')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'roommateTurnOff' })).toBeInTheDocument();
    // The post is public on its own: no "nobody sees it", and a link to it.
    expect(screen.queryByText('roommateListingHiddenLandlord')).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'roommateViewPost' }));
    expect(screen.getByTestId('where')).toHaveTextContent('/apartments/5');
  });

  it("tells the landlord their own notice is not seen while the listing is not published", async () => {
    session.user = person(LANDLORD);
    api.getRoommateWanted.mockResolvedValue(state({ isLookingForRoommate: true, soughtByUserId: LANDLORD, listingIsActive: false }));
    show(true);

    expect(await screen.findByText('roommateListingHiddenLandlord')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'roommateViewListing' })).not.toBeInTheDocument();
  });

  it('links to the listing while it is published', async () => {
    api.getRoommateWanted.mockResolvedValue(state());
    show();

    fireEvent.click(await screen.findByRole('button', { name: 'roommateViewListing' }));

    expect(screen.getByTestId('where')).toHaveTextContent('/apartments/5');
  });

  it("does not let a tenant take down somebody else's notice", async () => {
    api.getRoommateWanted.mockResolvedValue(state({ isLookingForRoommate: true, soughtByUserId: MILOS }));
    show();

    expect(await screen.findByText(/roommateTenancyByTenant.*Miloš M/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'roommateTurnOff' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'roommateTurnOn' })).not.toBeInTheDocument();
  });

  it("lets the landlord take down a tenant's roommate post", async () => {
    session.user = person(LANDLORD);
    api.getRoommateWanted.mockResolvedValue(state({ isLookingForRoommate: true, soughtByUserId: ANA, listingIsActive: false }));
    api.setRoommateWanted.mockResolvedValue(state({ listingIsActive: false }));
    show(true);

    expect(await screen.findByText(/roommateTenancyByTenant.*Ana Anić/)).toBeInTheDocument();
    expect(screen.queryByText('roommateListingHiddenLandlord')).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'roommateTurnOff' }));

    await waitFor(() => expect(api.setRoommateWanted).toHaveBeenCalledWith(5, false));
  });

  it('shows nothing when it may not be managed from here', async () => {
    api.getRoommateWanted.mockRejectedValue(new Error('403'));
    const { container } = show();

    await waitFor(() => expect(api.getRoommateWanted).toHaveBeenCalled());
    expect(container).toBeEmptyDOMElement();
  });

  it('says so when the change was not saved', async () => {
    api.getRoommateWanted.mockResolvedValue(state());
    api.setRoommateWanted.mockRejectedValue(new Error('500'));
    show();

    fireEvent.click(await screen.findByRole('button', { name: 'roommateTurnOn' }));

    expect(await screen.findByText('roommateUpdateFailed')).toBeInTheDocument();
  });
});
