import React, { useState, useEffect } from 'react';
import {
    Container,
    Typography,
    Box,
    Paper,
    Grid,
    Card,
    CardContent,
    CardActions,
    Button,
    Chip,
    IconButton,
    CircularProgress,
    Alert,
    Dialog,
    DialogTitle,
    DialogContent,
    DialogActions,
    TextField,
} from '@mui/material';
import {
    Delete as DeleteIcon,
    Add as AddIcon,
    Search as SearchIcon,
    LocationOn as LocationIcon,
    Bed as BedIcon,
    Euro as EuroIcon,
} from '@mui/icons-material';
import { useTranslation } from 'react-i18next';
import { getApiErrorMessage } from '../../shared/utils/apiError';
import { useNavigate } from 'react-router-dom';
import { savedSearchesApi, SavedSearch, SavedSearchInput } from '../../shared/api/savedSearches';
import { useAuth } from '../../shared/context/AuthContext';

/** Converts a SavedSearch into URLSearchParams for /apartments route. */
const buildSearchParams = (search: SavedSearch): string => {
    const params = new URLSearchParams();
    if (search.city)           params.set('city',           search.city);
    if (search.minRent)        params.set('minRent',        String(search.minRent));
    if (search.maxRent)        params.set('maxRent',        String(search.maxRent));
    if (search.numberOfRooms)  params.set('numberOfRooms',  String(search.numberOfRooms));
    if (search.apartmentType != null) params.set('apartmentType', String(search.apartmentType));
    if (search.listingType  != null)  params.set('listingType',   String(search.listingType));
    if (search.isFurnished)    params.set('isFurnished',    'true');
    if (search.isPetFriendly)  params.set('isPetFriendly',  'true');
    if (search.hasParking)     params.set('hasParking',     'true');
    if (search.hasBalcony)     params.set('hasBalcony',     'true');
    return params.toString();
};

export const SavedSearchesPage: React.FC = () => {
    const { t } = useTranslation(['savedSearches']);
    const navigate = useNavigate();
    const { user } = useAuth();
    const [searches, setSearches] = useState<SavedSearch[]>([]);
    const [loading, setLoading] = useState(true);
    const [error, setError] = useState('');
    const [newSearchOpen, setNewSearchOpen] = useState(false);
    const [saving, setSaving] = useState(false);
    const [deleteTargetId, setDeleteTargetId] = useState<number | null>(null);
    const [deleting, setDeleting] = useState(false);
    const [newSearchForm, setNewSearchForm] = useState<SavedSearchInput>({
        searchName: '',
        city: '',
        minRent: undefined,
        maxRent: undefined,
        numberOfRooms: undefined,
    });

    useEffect(() => {
        if (user?.userId) {
            loadSearches();
        }
    }, [user]);

    const loadSearches = async () => {
        try {
            setLoading(true);
            setError('');
            const data = await savedSearchesApi.getUserSavedSearches(user!.userId);
            setSearches(data);
        } catch (err: unknown) {
            console.error('Error loading saved searches:', err);
            setError(getApiErrorMessage(err, t));
        } finally {
            setLoading(false);
        }
    };

    const handleOpenNewSearch = () => {
        setNewSearchForm({ searchName: '', city: '', minRent: undefined, maxRent: undefined, numberOfRooms: undefined });
        setNewSearchOpen(true);
    };

    const handleCreateSearch = async () => {
        if (!newSearchForm.searchName.trim()) return;
        try {
            setSaving(true);
            const created = await savedSearchesApi.createSavedSearch(newSearchForm);
            setSearches([...searches, created]);
            setNewSearchOpen(false);
        } catch (err: unknown) {
            setError(getApiErrorMessage(err, t));
        } finally {
            setSaving(false);
        }
    };

    const handleDelete = (id: number) => {
        setDeleteTargetId(id);
    };

    const confirmDelete = async () => {
        if (deleteTargetId === null) return;
        const id = deleteTargetId;
        try {
            setDeleting(true);
            await savedSearchesApi.deleteSavedSearch(id);
            setSearches(prev => prev.filter(s => s.savedSearchId !== id));
            setDeleteTargetId(null);
        } catch (err) {
            console.error('Error deleting search:', err);
            setDeleteTargetId(null);
            setError(t('failedToDelete', 'Greška pri brisanju pretrage'));
        } finally {
            setDeleting(false);
        }
    };

    if (loading) {
        return (
            <Container maxWidth="lg" sx={{ py: 4, display: 'flex', justifyContent: 'center' }}>
                <CircularProgress />
            </Container>
        );
    }

    return (
        <Container maxWidth="lg" sx={{ py: 4 }}>
            <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mb: 4 }}>
                <Typography variant="h4" component="h1">
                    {t('title')}
                </Typography>
                <Button
                    variant="contained"
                    color="primary"
                    startIcon={<AddIcon />}
                    size="large"
                    onClick={handleOpenNewSearch}
                >
                    {t('createNew')}
                </Button>
            </Box>

            {error && (
                <Alert severity="error" sx={{ mb: 3 }} onClose={() => setError('')}>
                    {error}
                </Alert>
            )}

            {searches.length === 0 ? (
                <Paper sx={{ p: 6, textAlign: 'center' }}>
                    <SearchIcon sx={{ fontSize: 80, color: 'text.secondary', mb: 2 }} />
                    <Typography variant="h6" gutterBottom>
                        {t('noSearches')}
                    </Typography>
                    <Typography variant="body2" color="text.secondary" paragraph>
                        {t('noSearchesDescription')}
                    </Typography>
                    <Button
                        variant="contained"
                        color="primary"
                        startIcon={<AddIcon />}
                        sx={{ mt: 2 }}
                        onClick={handleOpenNewSearch}
                    >
                        {t('createNew')}
                    </Button>
                </Paper>
            ) : (
                <Grid container spacing={3}>
                    {searches.map(search => (
                        <Grid item xs={12} sm={6} md={4} key={search.savedSearchId}>
                            <Card
                                sx={{
                                    height: '100%',
                                    display: 'flex',
                                    flexDirection: 'column',
                                    transition: 'transform 0.2s, box-shadow 0.2s',
                                    '&:hover': {
                                        transform: 'translateY(-4px)',
                                        boxShadow: 4,
                                    }
                                }}
                            >
                                <CardContent sx={{ flexGrow: 1 }}>
                                    <Typography variant="h6" gutterBottom>
                                        {search.searchName}
                                    </Typography>

                                    <Box sx={{ display: 'flex', flexDirection: 'column', gap: 1, mt: 2 }}>
                                        {search.city && (
                                            <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
                                                <LocationIcon fontSize="small" color="action" />
                                                <Typography variant="body2" color="text.secondary">
                                                    {search.city}
                                                </Typography>
                                            </Box>
                                        )}

                                        {search.numberOfRooms && (
                                            <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
                                                <BedIcon fontSize="small" color="action" />
                                                <Typography variant="body2" color="text.secondary">
                                                    {search.numberOfRooms} rooms
                                                </Typography>
                                            </Box>
                                        )}

                                        {search.minRent && search.maxRent && (
                                            <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
                                                <EuroIcon fontSize="small" color="action" />
                                                <Typography variant="body2" color="text.secondary">
                                                    €{search.minRent} - €{search.maxRent}
                                                </Typography>
                                            </Box>
                                        )}
                                    </Box>

                                    <Box sx={{ display: 'flex', gap: 0.5, flexWrap: 'wrap', mt: 2 }}>
                                        {search.isFurnished && (
                                            <Chip label={t('chips.furnished')} size="small" />
                                        )}
                                        {search.hasParking && (
                                            <Chip label={t('chips.parking')} size="small" />
                                        )}
                                        {search.hasBalcony && (
                                            <Chip label={t('chips.balcony')} size="small" />
                                        )}
                                        {search.isPetFriendly && (
                                            <Chip label={t('chips.petFriendly')} size="small" color="success" />
                                        )}
                                    </Box>
                                </CardContent>

                                <CardActions sx={{ justifyContent: 'space-between', px: 2, pb: 2 }}>
                                    <Button
                                        size="small"
                                        color="primary"
                                        startIcon={<SearchIcon />}
                                        onClick={() => navigate(`/apartments?${buildSearchParams(search)}`)}
                                    >
                                        {t('applySearch', 'Primeni pretragu')}
                                    </Button>
                                    <IconButton
                                        size="small"
                                        color="error"
                                        onClick={() => handleDelete(search.savedSearchId)}
                                    >
                                        <DeleteIcon />
                                    </IconButton>
                                </CardActions>
                            </Card>
                        </Grid>
                    ))}
                </Grid>
            )}
            {/* New Search Dialog */}
            <Dialog open={newSearchOpen} onClose={() => setNewSearchOpen(false)} maxWidth="sm" fullWidth>
                <DialogTitle>{t('createNew')}</DialogTitle>
                <DialogContent>
                    <TextField
                        fullWidth
                        label={t('searchName')}
                        value={newSearchForm.searchName}
                        onChange={(e) => setNewSearchForm({ ...newSearchForm, searchName: e.target.value })}
                        margin="normal"
                        required
                        autoFocus
                    />
                    <TextField
                        fullWidth
                        label={t('filters.city')}
                        value={newSearchForm.city ?? ''}
                        onChange={(e) => setNewSearchForm({ ...newSearchForm, city: e.target.value || undefined })}
                        margin="normal"
                    />
                    <Box sx={{ display: 'flex', gap: 2 }}>
                        <TextField
                            fullWidth
                            label={t('filters.minRent')}
                            type="number"
                            value={newSearchForm.minRent ?? ''}
                            onChange={(e) => setNewSearchForm({ ...newSearchForm, minRent: e.target.value ? Number(e.target.value) : undefined })}
                            margin="normal"
                            inputProps={{ min: 0 }}
                        />
                        <TextField
                            fullWidth
                            label={t('filters.maxRent')}
                            type="number"
                            value={newSearchForm.maxRent ?? ''}
                            onChange={(e) => setNewSearchForm({ ...newSearchForm, maxRent: e.target.value ? Number(e.target.value) : undefined })}
                            margin="normal"
                            inputProps={{ min: 0 }}
                        />
                    </Box>
                    <TextField
                        fullWidth
                        label={t('filters.rooms')}
                        type="number"
                        value={newSearchForm.numberOfRooms ?? ''}
                        onChange={(e) => setNewSearchForm({ ...newSearchForm, numberOfRooms: e.target.value ? Number(e.target.value) : undefined })}
                        margin="normal"
                        inputProps={{ min: 1, max: 10 }}
                    />
                </DialogContent>
                <DialogActions>
                    <Button onClick={() => setNewSearchOpen(false)}>{t('common:cancel', { defaultValue: 'Cancel' })}</Button>
                    <Button
                        variant="contained"
                        onClick={handleCreateSearch}
                        disabled={saving || !newSearchForm.searchName.trim()}
                    >
                        {saving ? <CircularProgress size={20} /> : t('saveSearch')}
                    </Button>
                </DialogActions>
            </Dialog>

            {/* Delete Confirmation Dialog */}
            <Dialog open={deleteTargetId !== null} onClose={() => !deleting && setDeleteTargetId(null)} maxWidth="xs" fullWidth>
                <DialogTitle>{t('deleteSearch', 'Obriši pretragu')}</DialogTitle>
                <DialogContent>
                    <Typography>{t('confirmDelete')}</Typography>
                </DialogContent>
                <DialogActions sx={{ px: 3, pb: 2 }}>
                    <Button onClick={() => setDeleteTargetId(null)} disabled={deleting}>
                        {t('common:cancel', { defaultValue: 'Otkaži' })}
                    </Button>
                    <Button variant="contained" color="error" onClick={confirmDelete} disabled={deleting}>
                        {deleting ? <CircularProgress size={20} /> : t('deleteSearch', 'Obriši')}
                    </Button>
                </DialogActions>
            </Dialog>
        </Container>
    );
};
