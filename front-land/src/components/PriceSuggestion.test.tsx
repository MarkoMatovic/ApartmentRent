import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fireEvent, render, screen } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import type { PricePredictionResponse } from '../shared/types/analytics';

const api = vi.hoisted(() => ({ predictPrice: vi.fn() }));
vi.mock('../shared/api/analytics', () => ({ mlApi: api }));
vi.mock('react-i18next', () => ({
  useTranslation: () => ({
    t: (key: string, values?: Record<string, unknown>) => (values ? `${key} ${JSON.stringify(values)}` : key),
  }),
}));

import PriceSuggestion from './PriceSuggestion';

const estimate = (over: Partial<PricePredictionResponse> = {}): PricePredictionResponse => ({
  predictedPrice: 600, priceLow: 540, priceHigh: 660, method: 'comparables', basedOnCount: 12, sameCity: true, message: '',
  ...over,
});

const show = (onPriceSelected = vi.fn()) => {
  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { mutations: { retry: false } } })}>
      <PriceSuggestion apartmentData={{ sizeSquareMeters: 60, numberOfRooms: 2, city: 'Beograd' }} onPriceSelected={onPriceSelected} />
    </QueryClientProvider>,
  );
  fireEvent.click(screen.getByRole('button', { name: 'getPriceSuggestion' }));
  return onPriceSelected;
};

beforeEach(() => api.predictPrice.mockReset());

describe('PriceSuggestion', () => {
  it('shows the suggested rent with its range and the listings it is based on, and can use it', async () => {
    api.predictPrice.mockResolvedValue(estimate());
    const onPriceSelected = show();

    expect(await screen.findByText('€600')).toBeInTheDocument();
    expect(screen.getByText(/pricePredictor\.range.*€540.*€660/)).toBeInTheDocument();
    expect(screen.getByText(/pricePredictor\.basisSameCity.*"count":12/)).toBeInTheDocument();
    expect(screen.getByText('pricePredictor.equipmentNote')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'useThisPrice' }));
    expect(onPriceSelected).toHaveBeenCalledWith(600);
  });

  it('says when the city has too few listings and all cities were used', async () => {
    api.predictPrice.mockResolvedValue(estimate({ sameCity: false, basedOnCount: 30 }));
    show();

    expect(await screen.findByText(/pricePredictor\.basisAllCities.*"count":30/)).toBeInTheDocument();
  });

  it('names the model when the estimate comes from it, without the equipment note', async () => {
    api.predictPrice.mockResolvedValue(estimate({ method: 'model', basedOnCount: 450 }));
    show();

    expect(await screen.findByText(/pricePredictor\.basisModel.*"count":450/)).toBeInTheDocument();
    expect(screen.queryByText('pricePredictor.equipmentNote')).not.toBeInTheDocument();
  });

  it('offers no price when there are too few listings', async () => {
    api.predictPrice.mockResolvedValue(estimate({ method: 'unavailable', predictedPrice: 0, priceLow: 0, priceHigh: 0, basedOnCount: 0 }));
    show();

    expect(await screen.findByText('machineLearning:pricePredictor.unavailable')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'useThisPrice' })).not.toBeInTheDocument();
  });
});
