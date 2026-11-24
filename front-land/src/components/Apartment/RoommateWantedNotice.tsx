import React from 'react';
import { Alert, Box, Button, Typography, alpha } from '@mui/material';
import type { Theme } from '@mui/material/styles';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { apartmentsApi } from '../../shared/api/apartments';
import { billsApi } from '../../shared/api/bills';
import { TENANCIES_KEY } from '../../shared/api/queryKeys';
import { useAuth } from '../../shared/context/AuthContext';
import { GetApartmentDto } from '../../shared/types/apartment';

interface Props {
  apartment: GetApartmentDto;
  /** People whose roommate profile names this apartment. */
  interestedCount: number;
}

const boxSx = {
  mt: 2, p: 2, borderRadius: 2,
  bgcolor: (theme: Theme) => alpha(theme.palette.success.main, 0.08),
  border: 1,
  borderColor: 'success.light',
} as const;

/**
 * The "a roommate is wanted here" part of a listing. Visitors see who is looking and can write to them;
 * whoever put the notice up (the landlord, or a tenant who lives there) can take it down; a tenant who
 * lives there and is not looking yet can put it up.
 */
const RoommateWantedNotice: React.FC<Props> = ({ apartment, interestedCount }) => {
  const { t, i18n } = useTranslation('apartments');
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { user } = useAuth();

  const isOwner = !!user && user.userId === apartment.landlordId;
  const isSeeker = !!user && apartment.isLookingForRoommate && user.userId === apartment.roommateSoughtByUserId;

  const { data: tenancies } = useQuery({
    queryKey: [TENANCIES_KEY],
    queryFn: billsApi.getTenancies,
    enabled: !!user && !isOwner,
    retry: false,
  });
  const livesHere = !!user && !!tenancies?.some(tenancy =>
    tenancy.apartmentId === apartment.apartmentId && tenancy.status === 'active' && !tenancy.isLandlord
    && tenancy.members.some(m => m.userId === user.userId && !m.leftDate));

  const toggle = useMutation({
    mutationFn: (on: boolean) => apartmentsApi.setRoommateWanted(apartment.apartmentId, on),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['apartment'] });
      queryClient.invalidateQueries({ queryKey: ['apartments'] });
      queryClient.invalidateQueries({ queryKey: ['myApartments'] });
      queryClient.invalidateQueries({ queryKey: ['roommate-wanted'] });
    },
  });

  const until = apartment.roommateSoughtUntil
    ? new Date(apartment.roommateSoughtUntil).toLocaleDateString(i18n.language)
    : null;
  const failed = toggle.isError && (
    <Alert severity="error" sx={{ mt: 1 }}>{t('roommateUpdateFailed')}</Alert>
  );

  if (!apartment.isLookingForRoommate) {
    if (!isOwner && !livesHere) return null;
    return (
      <Box sx={{ ...boxSx, bgcolor: 'action.hover', borderColor: 'divider' }}>
        {livesHere && (
          <Typography variant="body2" sx={{ mb: 1.5 }}>{t('roommateTenantHint')}</Typography>
        )}
        <Button size="small" variant="outlined" color="success" disabled={toggle.isPending}
          onClick={() => toggle.mutate(true)}>
          {t('roommateTurnOn')}
        </Button>
        {failed}
      </Box>
    );
  }

  if (isSeeker || isOwner) {
    return (
      <Box sx={boxSx}>
        <Typography variant="body2" fontWeight="bold" color="success.dark" gutterBottom>
          {t('roommateNoticeTitle')}
        </Typography>
        <Typography variant="body2" color="success.dark" sx={{ mb: 1.5 }}>
          {isSeeker
            ? t('roommateOwnNotice')
            : t('roommateNoticeByTenant', { name: apartment.roommateSoughtByName ?? '' })}
          {until && ` ${t('roommateWantedUntil', { date: until })}`}
        </Typography>
        <Button size="small" variant="outlined" color="success" disabled={toggle.isPending}
          onClick={() => toggle.mutate(false)}>
          {t('roommateTurnOff')}
        </Button>
        {failed}
      </Box>
    );
  }

  const writeTo = apartment.roommateSoughtByUserId ?? apartment.landlordId;
  const city = apartment.city?.trim();

  return (
    <Box sx={boxSx}>
      <Typography variant="body2" fontWeight="bold" color="success.dark" gutterBottom>
        {t('roommateNoticeTitle')}
      </Typography>
      <Typography variant="body2" color="success.dark" sx={{ mb: 1.5 }}>
        {apartment.roommateSoughtByTenant
          ? t('roommateNoticeByTenant', { name: apartment.roommateSoughtByName ?? '' })
          : t('roommateNoticeByLandlord')}
      </Typography>
      <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap' }}>
        {writeTo && (
          <Button size="small" variant="contained" color="success"
            onClick={() => navigate(user
              ? `/chat?userId=${writeTo}&apartmentTitle=${encodeURIComponent(apartment.title ?? '')}`
              : '/login')}>
            {t('roommateNoticeMessage')}
          </Button>
        )}
        {interestedCount > 0 && (
          <Button size="small" variant="outlined" color="success"
            onClick={() => navigate(`/roommates?apartmentId=${apartment.apartmentId}`)}>
            {t('viewInterestedRoommates')}
          </Button>
        )}
        {city && (
          <Button size="small" variant="text" color="success"
            onClick={() => navigate(`/roommates?location=${encodeURIComponent(city)}`)}>
            {t('roommateNoticeBrowse', { city })}
          </Button>
        )}
      </Box>
    </Box>
  );
};

export default RoommateWantedNotice;
