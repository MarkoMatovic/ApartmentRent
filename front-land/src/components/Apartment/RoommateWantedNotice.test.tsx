import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { User } from '../../shared/types/user';
import type { GetApartmentDto } from '../../shared/types/apartment';
import type { Tenancy } from '../../shared/api/bills';

const session = vi.hoisted(() => ({ user: null as User | null, tenancies: [] as Tenancy[] }));
const api = vi.hoisted(() => ({ setRoommateWanted: vi.fn() }));

vi.mock('../../shared/context/AuthContext', () => ({
  useAuth: () => ({ user: session.user, isAuthenticated: session.user !== null }),
}));
vi.mock('../../shared/api/apartments', () => ({ apartmentsApi: api }));
vi.mock('../../shared/api/bills', () => ({ billsApi: { getTenancies: () => Promise.resolve(session.tenancies) } }));
vi.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string, values?: Record<string, unknown>) => (values ? `${key} ${JSON.stringify(values)}` : key),
    i18n: { language: 'sr' },
  }),
}));

import RoommateWantedNotice from './RoommateWantedNotice';

const LANDLORD = 10;
const ANA = 20;
const VISITOR = 30;

const person = (userId: number): User => ({
  userId, userGuid: `g${userId}`, firstName: 'X', lastName: 'Y', email: `${userId}@test.com`, isActive: true, tokenBalance: 0,
});

const listing = (over: Partial<GetApartmentDto> = {}): GetApartmentDto => ({
  apartmentId: 5, title: 'Stan na Vračaru', city: 'Beograd', landlordId: LANDLORD,
  isLookingForRoommate: false, roommateSoughtByUserId: null, roommateSoughtByTenant: false,
  ...over,
} as GetApartmentDto);

const anaLivesThere: Tenancy = {
  tenancyId: 1, apartmentId: 5, apartmentTitle: 'Stan na Vračaru', isLandlord: false, status: 'active',
  landlord: { userId: LANDLORD, name: 'Lazar' }, monthlyRent: 1, rentDueDay: 1, payeeName: 'L', payeeAccount: '1',
  startDate: '2026-10-01', openBills: 0,
  members: [{ userId: ANA, name: 'Ana Anić', joinedDate: '2026-10-01' }],
};

const Where = () => <div data-testid="where">{useLocation().pathname + useLocation().search}</div>;

const show = (apartment: GetApartmentDto, interestedCount = 0) => render(
  <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
    <MemoryRouter initialEntries={['/apartments/5']}>
      <Routes>
        <Route path="/apartments/5" element={<RoommateWantedNotice apartment={apartment} interestedCount={interestedCount} />} />
        <Route path="*" element={<Where />} />
      </Routes>
    </MemoryRouter>
  </QueryClientProvider>,
);

beforeEach(() => {
  session.user = null;
  session.tenancies = [];
  api.setRoommateWanted.mockReset().mockResolvedValue({ isLookingForRoommate: true, soughtByUserId: ANA });
});

describe('RoommateWantedNotice - visitors', () => {
  it('says the landlord is looking and writes to the landlord', async () => {
    session.user = person(VISITOR);
    show(listing({ isLookingForRoommate: true, roommateSoughtByUserId: LANDLORD }));

    expect(screen.getByText('roommateNoticeByLandlord')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'roommateNoticeMessage' }));

    expect(screen.getByTestId('where')).toHaveTextContent(`/chat?userId=${LANDLORD}&apartmentTitle=`);
  });

  it('names the tenant who is looking and writes to them, not the landlord', async () => {
    session.user = person(VISITOR);
    show(listing({ isLookingForRoommate: true, roommateSoughtByUserId: ANA, roommateSoughtByTenant: true, roommateSoughtByName: 'Ana Anić' }));

    expect(screen.getByText(/roommateNoticeByTenant.*Ana Anić/)).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'roommateNoticeMessage' }));

    expect(screen.getByTestId('where')).toHaveTextContent(`/chat?userId=${ANA}&`);
  });

  it('sends a visitor who is not signed in to sign in before writing', async () => {
    show(listing({ isLookingForRoommate: true, roommateSoughtByUserId: LANDLORD }));

    fireEvent.click(screen.getByRole('button', { name: 'roommateNoticeMessage' }));

    expect(screen.getByTestId('where')).toHaveTextContent('/login');
  });

  it('shows the interested roommates of this apartment, and everyone looking in the city', async () => {
    session.user = person(VISITOR);
    show(listing({ isLookingForRoommate: true, roommateSoughtByUserId: LANDLORD }), 2);

    fireEvent.click(screen.getByRole('button', { name: 'viewInterestedRoommates' }));
    expect(screen.getByTestId('where')).toHaveTextContent('/roommates?apartmentId=5');
  });

  it('links to everyone looking for a roommate in the same city', async () => {
    session.user = person(VISITOR);
    show(listing({ isLookingForRoommate: true, roommateSoughtByUserId: LANDLORD }));

    expect(screen.queryByRole('button', { name: 'viewInterestedRoommates' })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /roommateNoticeBrowse/ }));
    expect(screen.getByTestId('where')).toHaveTextContent('/roommates?location=Beograd');
  });

  it('shows nothing when no roommate is wanted and the visitor does not live there', () => {
    session.user = person(VISITOR);
    const { container } = show(listing());

    expect(container).toBeEmptyDOMElement();
  });
});

describe('RoommateWantedNotice - people it belongs to', () => {
  it('lets a tenant who lives there put it up', async () => {
    session.user = person(ANA);
    session.tenancies = [anaLivesThere];
    show(listing());

    fireEvent.click(await screen.findByRole('button', { name: 'roommateTurnOn' }));

    await waitFor(() => expect(api.setRoommateWanted).toHaveBeenCalledWith(5, true));
    expect(screen.getByText('roommateTenantHint')).toBeInTheDocument();
  });

  it('does not offer it to a tenant who has moved out', async () => {
    session.user = person(ANA);
    session.tenancies = [{ ...anaLivesThere, members: [{ ...anaLivesThere.members[0], leftDate: '2026-11-01' }] }];
    const { container } = show(listing());

    await waitFor(() => expect(container).toBeEmptyDOMElement());
  });

  it('shows the seeker their own notice, that it comes down with the listing, and lets them take it down', async () => {
    session.user = person(ANA);
    session.tenancies = [anaLivesThere];
    show(listing({ isLookingForRoommate: true, roommateSoughtByUserId: ANA, roommateSoughtByTenant: true, roommateSoughtUntil: '2027-01-11T10:00:00Z' }));

    expect(screen.getByText(/roommateOwnNotice roommateWantedUntil/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'roommateNoticeMessage' })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'roommateTurnOff' }));

    await waitFor(() => expect(api.setRoommateWanted).toHaveBeenCalledWith(5, false));
  });

  it("lets the landlord take down a tenant's notice, without inviting them to write to themselves", async () => {
    session.user = person(LANDLORD);
    show(listing({ isLookingForRoommate: true, roommateSoughtByUserId: ANA, roommateSoughtByTenant: true, roommateSoughtByName: 'Ana Anić' }));

    expect(screen.getByText(/roommateNoticeByTenant.*Ana Anić/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'roommateNoticeMessage' })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'roommateTurnOff' }));

    await waitFor(() => expect(api.setRoommateWanted).toHaveBeenCalledWith(5, false));
  });

  it('says so when the change was not saved', async () => {
    session.user = person(LANDLORD);
    api.setRoommateWanted.mockRejectedValue(new Error('500'));
    show(listing());

    fireEvent.click(screen.getByRole('button', { name: 'roommateTurnOn' }));

    expect(await screen.findByText('roommateUpdateFailed')).toBeInTheDocument();
  });
});
