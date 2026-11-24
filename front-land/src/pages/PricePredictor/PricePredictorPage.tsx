import React, { useState, useEffect } from 'react';
import {
    Container,
    Typography,
    Box,
    Paper,
    Grid,
    TextField,
    Button,
    FormControlLabel,
    Checkbox,
    Card,
    CardContent,
    Alert,
    CircularProgress,
    Divider,
} from '@mui/material';
import {
    TrendingUp as TrendingUpIcon,
    Calculate as CalculateIcon,
    CheckCircle as CheckCircleIcon,
    Info as InfoIcon,
} from '@mui/icons-material';
import { useTranslation } from 'react-i18next';
import { machineLearningApi, PricePredictionRequest, PricePredictionResponse } from '../../shared/api/machineLearning';
import PriceEstimateBasis from '../../components/PriceEstimateBasis';

export const PricePredictorPage: React.FC = () => {
    const { t } = useTranslation(['machineLearning']);
    const [formData, setFormData] = useState<PricePredictionRequest>({
        city: '',
        numberOfRooms: 2,
        sizeSquareMeters: 60,
        apartmentType: 0,
        isFurnished: false,
        hasBalcony: false,
        hasParking: false,
        hasElevator: false,
    });
    const [prediction, setPrediction] = useState<PricePredictionResponse | null>(null);
    const [loading, setLoading] = useState(false);
    const [failed, setFailed] = useState(false);
    // Whether any estimate can be made yet (enough published rentals, or a trained model).
    const [canPredict, setCanPredict] = useState(false);
    const [checking, setChecking] = useState(true);

    useEffect(() => {
        machineLearningApi.canPredict()
            .then(setCanPredict)
            .catch(() => setCanPredict(false))
            .finally(() => setChecking(false));
    }, []);

    const handleSubmit = async (e: React.FormEvent) => {
        e.preventDefault();
        if (!canPredict) return;
        try {
            setLoading(true);
            setFailed(false);
            setPrediction(await machineLearningApi.predictPrice(formData));
        } catch {
            setFailed(true);
        } finally {
            setLoading(false);
        }
    };

    const handleChange = (field: keyof PricePredictionRequest, value: string | number | boolean) => {
        setFormData(prev => ({ ...prev, [field]: value }));
        setPrediction(null);
    };

    if (checking) {
        return (
            <Container maxWidth="lg" sx={{ py: 4, display: 'flex', justifyContent: 'center' }}>
                <CircularProgress />
            </Container>
        );
    }

    const features: Array<[keyof PricePredictionRequest, string]> = [
        ['isFurnished', 'pricePredictor.furnished'],
        ['hasBalcony', 'pricePredictor.balcony'],
        ['hasParking', 'pricePredictor.parking'],
        ['hasElevator', 'pricePredictor.elevator'],
    ];

    return (
        <Container maxWidth="lg" sx={{ py: 4 }}>
            <Box sx={{ textAlign: 'center', mb: 4 }}>
                <TrendingUpIcon sx={{ fontSize: 60, color: 'primary.main', mb: 2 }} />
                <Typography variant="h4" component="h1" gutterBottom>
                    {t('pricePredictor.title')}
                </Typography>
                <Typography variant="body1" color="text.secondary">
                    {t('pricePredictor.subtitle')}
                </Typography>
            </Box>

            {!canPredict && (
                <Alert severity="info" icon={<InfoIcon />} sx={{ mb: 3 }}>
                    {t('pricePredictor.notAvailable')}
                </Alert>
            )}

            <Grid container spacing={3}>
                <Grid item xs={12} md={7}>
                    <Paper sx={{ p: 3 }}>
                        <Typography variant="h6" component="h2" gutterBottom>
                            {t('pricePredictor.details')}
                        </Typography>
                        <Divider sx={{ mb: 3 }} />

                        <form onSubmit={handleSubmit}>
                            <Grid container spacing={2}>
                                <Grid item xs={12}>
                                    <TextField
                                        fullWidth
                                        label={t('pricePredictor.city')}
                                        value={formData.city}
                                        onChange={(e) => handleChange('city', e.target.value)}
                                        required
                                        disabled={!canPredict}
                                    />
                                </Grid>

                                <Grid item xs={12} sm={6}>
                                    <TextField
                                        fullWidth
                                        type="number"
                                        label={t('pricePredictor.rooms')}
                                        value={formData.numberOfRooms}
                                        onChange={(e) => handleChange('numberOfRooms', parseInt(e.target.value))}
                                        inputProps={{ min: 1, max: 10 }}
                                        required
                                        disabled={!canPredict}
                                    />
                                </Grid>

                                <Grid item xs={12} sm={6}>
                                    <TextField
                                        fullWidth
                                        type="number"
                                        label={t('pricePredictor.size')}
                                        value={formData.sizeSquareMeters}
                                        onChange={(e) => handleChange('sizeSquareMeters', parseInt(e.target.value))}
                                        inputProps={{ min: 10, max: 500 }}
                                        required
                                        disabled={!canPredict}
                                    />
                                </Grid>

                                <Grid item xs={12}>
                                    <Typography variant="subtitle2" gutterBottom sx={{ mt: 1 }}>
                                        {t('pricePredictor.features')}
                                    </Typography>
                                    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 1 }}>
                                        {features.map(([field, label]) => (
                                            <FormControlLabel
                                                key={field}
                                                control={
                                                    <Checkbox
                                                        checked={Boolean(formData[field])}
                                                        onChange={(e) => handleChange(field, e.target.checked)}
                                                        disabled={!canPredict}
                                                    />
                                                }
                                                label={t(label)}
                                            />
                                        ))}
                                    </Box>
                                </Grid>

                                <Grid item xs={12}>
                                    <Button
                                        type="submit"
                                        variant="contained"
                                        color="primary"
                                        size="large"
                                        fullWidth
                                        disabled={loading || !canPredict}
                                        startIcon={loading ? <CircularProgress size={20} /> : <CalculateIcon />}
                                        sx={{ mt: 2 }}
                                    >
                                        {loading ? t('pricePredictor.calculating') : t('pricePredictor.predict')}
                                    </Button>
                                    {failed && <Alert severity="error" sx={{ mt: 2 }}>{t('pricePredictor.error')}</Alert>}
                                </Grid>
                            </Grid>
                        </form>
                    </Paper>
                </Grid>

                <Grid item xs={12} md={5}>
                    {prediction && prediction.method !== 'unavailable' ? (
                        <Card sx={{ bgcolor: 'primary.main', color: 'primary.contrastText', position: 'sticky', top: 100 }}>
                            <CardContent sx={{ textAlign: 'center', py: 4 }}>
                                <CheckCircleIcon sx={{ fontSize: 60, mb: 2 }} />
                                <Typography variant="h6" component="h2" gutterBottom>
                                    {t('pricePredictor.predictedPrice')}
                                </Typography>
                                <Typography variant="h2" sx={{ fontWeight: 'bold', my: 2 }}>
                                    €{Math.round(prediction.predictedPrice).toLocaleString()}
                                </Typography>
                                <Typography variant="body2" sx={{ opacity: 0.9, mb: 2 }}>
                                    {t('pricePredictor.perMonth')}
                                </Typography>
                                <Box sx={{ pt: 2, borderTop: 1, borderColor: 'primary.light' }}>
                                    <PriceEstimateBasis estimate={prediction} color="primary.contrastText" />
                                </Box>
                            </CardContent>
                        </Card>
                    ) : prediction ? (
                        <Alert severity="info" sx={{ position: 'sticky', top: 100 }}>
                            {t('pricePredictor.unavailable')}
                        </Alert>
                    ) : (
                        <Paper sx={{ p: 4, textAlign: 'center', bgcolor: 'background.default', position: 'sticky', top: 100 }}>
                            <CalculateIcon sx={{ fontSize: 80, color: 'text.disabled', mb: 2 }} />
                            <Typography variant="h6" component="h2" color="text.secondary" gutterBottom>
                                {t('pricePredictor.readyTitle')}
                            </Typography>
                            <Typography variant="body2" color="text.secondary">
                                {t('pricePredictor.readyHint')}
                            </Typography>
                        </Paper>
                    )}
                </Grid>
            </Grid>
        </Container>
    );
};
