import React, { useState } from 'react';
import { Alert, Box, Button, Grid, InputAdornment, Paper, Skeleton, TextField, Typography } from '@mui/material';
import { AutoAwesome as SmartIcon, Close as CloseIcon } from '@mui/icons-material';
import { useQuery } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { apartmentsApi } from '../../shared/api/apartments';
import ApartmentCard from './ApartmentCard';

const SMART_SEARCH_MAX_LENGTH = 300;

interface BoxProps {
  /** Called with the description to search for. */
  onSearch: (query: string) => void;
}

/**
 * "Describe the apartment you are looking for": search by meaning, in the visitor's own words and any of the
 * four languages. Hidden while the server's model is not ready (it is downloaded on the first start).
 */
export const SmartSearchBox: React.FC<BoxProps> = ({ onSearch }) => {
  const { t } = useTranslation('apartments');
  const [text, setText] = useState('');
  const { data: status } = useQuery({
    queryKey: ['semantic-search-status'],
    queryFn: apartmentsApi.getSemanticSearchStatus,
    staleTime: 5 * 60_000,
    retry: false,
  });
  if (!status?.available) return null;

  const submit = (e: React.FormEvent) => {
    e.preventDefault();
    const query = text.trim();
    if (query) onSearch(query);
  };

  return (
    <Paper component="form" role="search" onSubmit={submit} variant="outlined" sx={{ p: 2, mb: 3, borderRadius: 3 }}>
      <Box sx={{ display: 'flex', gap: 1, flexDirection: { xs: 'column', sm: 'row' } }}>
        <TextField
          fullWidth
          size="small"
          label={t('smartSearchLabel')}
          placeholder={t('smartSearchPlaceholder')}
          value={text}
          onChange={e => setText(e.target.value)}
          inputProps={{ maxLength: SMART_SEARCH_MAX_LENGTH }}
          InputProps={{
            startAdornment: <InputAdornment position="start"><SmartIcon color="primary" fontSize="small" /></InputAdornment>,
          }}
        />
        <Button type="submit" variant="contained" disabled={!text.trim()} sx={{ minHeight: 40, flexShrink: 0 }}>
          {t('smartSearchButton')}
        </Button>
      </Box>
      <Typography variant="caption" color="text.secondary" sx={{ display: 'block', mt: 1 }}>
        {t('smartSearchHint')}
      </Typography>
    </Paper>
  );
};

interface ResultsProps {
  query: string;
  city?: string;
  maxRent?: number;
  onClear: () => void;
}

/** The listings closest to the description, best first, in place of the usual list. */
export const SmartSearchResults: React.FC<ResultsProps> = ({ query, city, maxRent, onClear }) => {
  const { t } = useTranslation('apartments');
  const { data, isLoading, isError } = useQuery({
    queryKey: ['apartments', 'semantic', query, city ?? '', maxRent ?? null],
    queryFn: () => apartmentsApi.semanticSearch(query, { city, maxRent }),
    retry: false,
  });

  return (
    <Box component="section" aria-labelledby="smart-results-title">
      <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 1, mb: 2, flexWrap: 'wrap' }}>
        <Typography id="smart-results-title" variant="body1" fontWeight={600}>
          {t('smartResultsTitle', { query })}
        </Typography>
        <Button size="small" startIcon={<CloseIcon />} onClick={onClear}>{t('smartBackToAll')}</Button>
      </Box>

      {isLoading ? (
        <Grid container spacing={3}>
          {[1, 2].map(i => (
            <Grid item xs={12} sm={6} key={i}><Skeleton variant="rectangular" height={200} /></Grid>
          ))}
        </Grid>
      ) : isError ? (
        <Alert severity="warning">{t('smartResultsFailed')}</Alert>
      ) : !data?.length ? (
        <Alert severity="info">{t('smartResultsNone')}</Alert>
      ) : (
        <Grid container spacing={3}>
          {data.map(apartment => (
            <Grid item xs={12} sm={6} key={apartment.apartmentId}>
              <ApartmentCard apartment={apartment} />
            </Grid>
          ))}
        </Grid>
      )}
    </Box>
  );
};
