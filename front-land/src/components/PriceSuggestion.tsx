import React, { useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import {
    Box,
    Button,
    Card,
    CardContent,
    Typography,
    CircularProgress,
    Alert,
    Divider,
} from '@mui/material';
import { AutoAwesome as AutoAwesomeIcon, TrendingUp as TrendingUpIcon } from '@mui/icons-material';
import { useTranslation } from 'react-i18next';
import { getApiErrorMessage } from '../shared/utils/apiError';
import { mlApi } from '../shared/api/analytics';
import { PricePredictionRequest, PricePredictionResponse } from '../shared/types/analytics';
import PriceEstimateBasis from './PriceEstimateBasis';

interface PriceSuggestionProps {
    apartmentData: PricePredictionRequest;
    onPriceSelected?: (price: number) => void;
}

/**
 * A suggested rent for the listing being written, with the range it most likely falls in and what it
 * is based on (similar listings, or the price model once there is enough data for one).
 */
const PriceSuggestion: React.FC<PriceSuggestionProps> = ({ apartmentData, onPriceSelected }) => {
    const { t } = useTranslation(['apartments', 'machineLearning']);
    const [estimate, setEstimate] = useState<PricePredictionResponse | null>(null);

    const predictMutation = useMutation({
        mutationFn: (data: PricePredictionRequest) => mlApi.predictPrice(data),
        onSuccess: setEstimate,
    });

    const handleGetSuggestion = () => {
        predictMutation.mutate(apartmentData);
    };

    const usable = estimate !== null && estimate.method !== 'unavailable';

    return (
        <Card sx={{ mt: 2, border: '2px dashed', borderColor: 'primary.main' }}>
            <CardContent>
                <Box sx={{ display: 'flex', alignItems: 'center', mb: 2 }}>
                    <AutoAwesomeIcon color="primary" sx={{ mr: 1 }} />
                    <Typography variant="h6">{t('aiPriceSuggestion')}</Typography>
                </Box>

                {!estimate && !predictMutation.isPending && (
                    <Box>
                        <Typography variant="body2" color="text.secondary" gutterBottom>
                            {t('aiPriceDesc')}
                        </Typography>
                        <Button
                            variant="contained"
                            startIcon={<TrendingUpIcon />}
                            onClick={handleGetSuggestion}
                            sx={{ mt: 2 }}
                            disabled={!apartmentData.sizeSquareMeters || !apartmentData.numberOfRooms}
                        >
                            {t('getPriceSuggestion')}
                        </Button>
                        {(!apartmentData.sizeSquareMeters || !apartmentData.numberOfRooms) && (
                            <Typography variant="caption" color="error" display="block" sx={{ mt: 1 }}>
                                {t('aiPriceFillFields')}
                            </Typography>
                        )}
                    </Box>
                )}

                {predictMutation.isPending && (
                    <Box sx={{ display: 'flex', alignItems: 'center', gap: 2 }}>
                        <CircularProgress size={24} />
                        <Typography>{t('aiPriceCalculating')}</Typography>
                    </Box>
                )}

                {predictMutation.isError && (
                    <Alert severity="error">
                        {t('aiPriceError')} {getApiErrorMessage(predictMutation.error, t, {}, '')}
                    </Alert>
                )}

                {estimate && !usable && (
                    <Alert severity="info">{t('machineLearning:pricePredictor.unavailable')}</Alert>
                )}

                {usable && (
                    <Box>
                        <Divider sx={{ my: 2 }} />
                        <Typography variant="body2" color="text.secondary">
                            {t('suggestedPrice')}
                        </Typography>
                        <Typography variant="h4" color="primary.main" sx={{ mb: 1 }}>
                            €{Math.round(estimate.predictedPrice).toLocaleString()}
                        </Typography>
                        <PriceEstimateBasis estimate={estimate} />

                        <Box sx={{ display: 'flex', gap: 2, mt: 2, flexWrap: 'wrap' }}>
                            <Button
                                variant="contained"
                                onClick={() => onPriceSelected?.(Math.round(estimate.predictedPrice))}
                                disabled={!onPriceSelected}
                            >
                                {t('useThisPrice')}
                            </Button>
                            <Button variant="outlined" onClick={handleGetSuggestion}>
                                {t('recalculate')}
                            </Button>
                        </Box>

                        <Alert severity="info" sx={{ mt: 2 }}>
                            {t('aiPriceDisclaimer')}
                        </Alert>
                    </Box>
                )}
            </CardContent>
        </Card>
    );
};

export default PriceSuggestion;
