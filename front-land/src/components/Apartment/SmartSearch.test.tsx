import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { ApartmentDto } from '../../shared/types/apartment';

const api = vi.hoisted(() => ({ getSemanticSearchStatus: vi.fn(), semanticSearch: vi.fn() }));
vi.mock('../../shared/api/apartments', () => ({ apartmentsApi: api }));
vi.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string, values?: Record<string, unknown>) => (values ? `${key} ${JSON.stringify(values)}` : key),
  }),
}));
vi.mock('./ApartmentCard', () => ({ default: ({ apartment }: { apartment: ApartmentDto }) => <div>card {apartment.title}</div> }));

import { SmartSearchBox, SmartSearchResults } from './SmartSearch';

const wrap = (ui: React.ReactElement) => render(
  <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
    <MemoryRouter>{ui}</MemoryRouter>
  </QueryClientProvider>,
);

const listing = (apartmentId: number, title: string) => ({ apartmentId, title, city: 'Beograd', rent: 500, address: 'x' } as ApartmentDto);

beforeEach(() => {
  api.getSemanticSearchStatus.mockReset();
  api.semanticSearch.mockReset();
});

describe('SmartSearchBox', () => {
  it('searches for the description in the visitor\'s own words', async () => {
    api.getSemanticSearchStatus.mockResolvedValue({ available: true });
    const onSearch = vi.fn();
    wrap(<SmartSearchBox onSearch={onSearch} />);

    const field = await screen.findByLabelText('smartSearchLabel');
    expect(screen.getByRole('button', { name: 'smartSearchButton' })).toBeDisabled();
    fireEvent.change(field, { target: { value: '  svetao stan sa terasom  ' } });
    fireEvent.click(screen.getByRole('button', { name: 'smartSearchButton' }));

    expect(onSearch).toHaveBeenCalledWith('svetao stan sa terasom');
  });

  it('is hidden while the server cannot search by meaning yet', async () => {
    api.getSemanticSearchStatus.mockResolvedValue({ available: false });
    const { container } = wrap(<SmartSearchBox onSearch={vi.fn()} />);

    await waitFor(() => expect(api.getSemanticSearchStatus).toHaveBeenCalled());
    expect(container).toBeEmptyDOMElement();
  });

  it('is hidden when the status cannot be read', async () => {
    api.getSemanticSearchStatus.mockRejectedValue(new Error('offline'));
    const { container } = wrap(<SmartSearchBox onSearch={vi.fn()} />);

    await waitFor(() => expect(api.getSemanticSearchStatus).toHaveBeenCalled());
    expect(container).toBeEmptyDOMElement();
  });
});

describe('SmartSearchResults', () => {
  it('shows the closest listings in the order the server ranked them, with the filters passed on', async () => {
    api.semanticSearch.mockResolvedValue([listing(2, 'Stan sa terasom'), listing(1, 'Kuća')]);
    wrap(<SmartSearchResults query="terasa" city="Beograd" maxRent={600} onClear={vi.fn()} />);

    const cards = await screen.findAllByText(/^card /);
    expect(cards.map(c => c.textContent)).toEqual(['card Stan sa terasom', 'card Kuća']);
    expect(api.semanticSearch).toHaveBeenCalledWith('terasa', { city: 'Beograd', maxRent: 600 });
    expect(screen.getByText(/smartResultsTitle.*terasa/)).toBeInTheDocument();
  });

  it('says so when nothing is close', async () => {
    api.semanticSearch.mockResolvedValue([]);
    wrap(<SmartSearchResults query="dvorac" onClear={vi.fn()} />);

    expect(await screen.findByText('smartResultsNone')).toBeInTheDocument();
  });

  it('says so when the search fails, and leads back to all listings', async () => {
    api.semanticSearch.mockRejectedValue(new Error('503'));
    const onClear = vi.fn();
    wrap(<SmartSearchResults query="terasa" onClear={onClear} />);

    expect(await screen.findByText('smartResultsFailed')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'smartBackToAll' }));
    expect(onClear).toHaveBeenCalled();
  });
});
