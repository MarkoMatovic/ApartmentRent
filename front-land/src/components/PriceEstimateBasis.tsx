import React from 'react';
import { Typography } from '@mui/material';
import { useTranslation } from 'react-i18next';
import type { PricePredictionResponse } from '../shared/types/analytics';

interface Props {
  estimate: PricePredictionResponse;
  /** Text colour, for use on a coloured card. */
  color?: string;
}

const euro = (value: number) => `€${Math.round(value).toLocaleString()}`;

/**
 * The range of a rent estimate and what it rests on, so nobody mistakes a rough figure for a precise one:
 * the model and its listings, or the rent per m² of listings in the same city or in all cities.
 */
const PriceEstimateBasis: React.FC<Props> = ({ estimate, color = 'text.secondary' }) => {
  const { t } = useTranslation('machineLearning');
  const basis = estimate.method === 'model'
    ? t('pricePredictor.basisModel', { count: estimate.basedOnCount })
    : estimate.sameCity
      ? t('pricePredictor.basisSameCity', { count: estimate.basedOnCount })
      : t('pricePredictor.basisAllCities', { count: estimate.basedOnCount });

  return (
    <>
      <Typography variant="body2" sx={{ color, fontWeight: 600 }}>
        {t('pricePredictor.range', { low: euro(estimate.priceLow), high: euro(estimate.priceHigh) })}
      </Typography>
      <Typography variant="body2" sx={{ color, mt: 0.5 }}>{basis}</Typography>
      {estimate.method === 'comparables' && (
        <Typography variant="caption" sx={{ color, display: 'block', mt: 0.5, opacity: 0.85 }}>
          {t('pricePredictor.equipmentNote')}
        </Typography>
      )}
    </>
  );
};

export default PriceEstimateBasis;
