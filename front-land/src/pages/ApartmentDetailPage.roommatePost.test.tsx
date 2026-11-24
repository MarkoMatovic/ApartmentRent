import { beforeEach, describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { GetApartmentDto } from '../shared/types/apartment';

const api = vi.hoisted(() => ({ getById: vi.fn() }));

vi.mock('../shared/api/apartments', () => ({ apartmentsApi: api }));
vi.mock('../shared/api/roommates', () => ({ roommatesApi: { getAll: () => Promise.resolve([]) } }));
vi.mock('../shared/api/analytics', () => ({ analyticsApi: { trackEvent: vi.fn() } }));
vi.mock('../shared/api/applicationsApi', () => ({ applicationsApi: { checkApprovalStatus: () => Promise.resolve(null) } }));
vi.mock('../shared/api/reviews', () => ({ reviewsApi: { createFavorite: vi.fn() } }));
vi.mock('../shared/context/AuthContext', () => ({
  useAuth: () => ({ user: { userId: 30, firstName: 'V', lastName: 'V' }, isAuthenticated: true }),
}));
vi.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string, values?: Record<string, unknown>) => (values ? `${key} ${JSON.stringify(values)}` : key),
  }),
}));
vi.mock('../components/Map/ApartmentMap', () => ({ default: () => null }));
vi.mock('../components/Apartment/ApartmentImageGallery', () => ({ default: () => null }));
vi.mock('../components/Review/ReviewsSection', () => ({ default: () => null }));
vi.mock('../components/Applications/ApplicationModal', () => ({ default: () => null }));
vi.mock('../components/Appointments/AppointmentModal', () => ({ default: () => null }));
vi.mock('../components/Modals/LandlordProfileModal', () => ({ default: () => null }));
vi.mock('../components/Apartment/ShareWithRoommateButton', () => ({ default: () => null }));
vi.mock('../components/Apartment/RoommateWantedNotice', () => ({ default: () => <div>roommate-notice</div> }));

import ApartmentDetailPage from './ApartmentDetailPage';

const apartment = (over: Partial<GetApartmentDto>): GetApartmentDto => ({
  apartmentId: 5, title: 'Stan na Vračaru', city: 'Beograd', address: 'Ulica 1', rent: 600,
  landlordId: 10, landlordName: 'Lazar L', isLookingForRoommate: false, ...over,
} as GetApartmentDto);

const open = () => render(
  <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
    <MemoryRouter initialEntries={['/apartments/5']}>
      <Routes><Route path="/apartments/:id" element={<ApartmentDetailPage />} /></Routes>
    </MemoryRouter>
  </QueryClientProvider>,
);

beforeEach(() => api.getById.mockReset());

describe('ApartmentDetailPage - a tenant looking for a roommate', () => {
  it('shows the post as a roommate post, not as an apartment for rent', async () => {
    api.getById.mockResolvedValue(apartment({
      isLookingForRoommate: true, roommateSoughtByTenant: true,
      roommateSoughtByUserId: 20, roommateSoughtByName: 'Ana Anić',
    }));
    open();

    expect(await screen.findByText(/roommatePostBanner.*Ana Anić/)).toBeInTheDocument();
    expect(screen.getByText('apartments:rentWholeApartment')).toBeInTheDocument();
    expect(screen.getByText('roommate-notice')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /apartments:applyForApartment/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /apartments:scheduleViewing/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /apartments:sendMessage/ })).not.toBeInTheDocument();
  });

  it('keeps a listing for rent as it was, also when the landlord is looking for a roommate', async () => {
    api.getById.mockResolvedValue(apartment({ isLookingForRoommate: true, roommateSoughtByTenant: false }));
    open();

    expect(await screen.findByRole('button', { name: /apartments:applyForApartment/ })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /apartments:scheduleViewing/ })).toBeInTheDocument();
    expect(screen.queryByText(/roommatePostBanner/)).not.toBeInTheDocument();
    expect(screen.getByText('apartments:rent')).toBeInTheDocument();
  });
});
