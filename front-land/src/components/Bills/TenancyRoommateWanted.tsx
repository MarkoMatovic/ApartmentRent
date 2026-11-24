import React from 'react';
import { Alert, Box, Button, Paper, Typography } from '@mui/material';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { apartmentsApi } from '../../shared/api/apartments';
import type { TenancyMember } from '../../shared/api/bills';
import { useAuth } from '../../shared/context/AuthContext';

interface Props {
  apartmentId: number;
  isLandlord: boolean;
  members: TenancyMember[];
}

const roommateWantedKey = (apartmentId: number) => ['roommate-wanted', apartmentId] as const;

/**
 * The "a roommate is wanted here" notice on the tenancy page. A tenant's notice is a roommate post of its own,
 * public whether or not the landlord's listing is published.
 */
const TenancyRoommateWanted: React.FC<Props> = ({ apartmentId, isLandlord, members }) => {
  const { t } = useTranslation('apartments');
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const { user } = useAuth();

  const notice = useQuery({
    queryKey: roommateWantedKey(apartmentId),
    queryFn: () => apartmentsApi.getRoommateWanted(apartmentId),
    retry: false,
  });

  const toggle = useMutation({
    mutationFn: (on: boolean) => apartmentsApi.setRoommateWanted(apartmentId, on),
    onSuccess: result => {
      queryClient.setQueryData(roommateWantedKey(apartmentId), result);
      queryClient.invalidateQueries({ queryKey: ['apartment'] });
      queryClient.invalidateQueries({ queryKey: ['apartments'] });
      queryClient.invalidateQueries({ queryKey: ['myApartments'] });
    },
  });

  // Somebody who may not manage it (or the apartment is gone) simply does not get the section.
  if (!notice.data || !user) return null;
  const { isLookingForRoommate, soughtByUserId, listingIsActive } = notice.data;

  const mine = isLookingForRoommate && soughtByUserId === user.userId;
  // A tenant can take down only their own notice; the landlord any on their apartment.
  const canTakeDown = isLookingForRoommate && (mine || isLandlord);
  const seekerName = members.find(m => m.userId === soughtByUserId)?.name ?? '';
  // A tenant's notice is public on its own (the apartment is rented, not offered again). The landlord's is
  // part of the listing, so nobody sees it while the listing is not published.
  const byTenant = isLookingForRoommate && soughtByUserId != null && members.some(m => m.userId === soughtByUserId);
  const hidden = isLandlord && !listingIsActive && !byTenant;

  let status: string;
  if (!isLookingForRoommate) status = isLandlord ? '' : t('roommateTenantHint');
  else if (mine) status = t('roommateOwnNotice');
  else if (byTenant) status = t('roommateTenancyByTenant', { name: seekerName });
  else status = t('roommateTenancyByLandlord');

  return (
    <Paper variant="outlined" sx={{ p: 3, borderRadius: 3, mb: 3 }}>
      <Typography variant="h6" component="h2" fontWeight={700} sx={{ mb: 1 }}>{t('lookingForRoommate')}</Typography>
      {status && <Typography variant="body2" sx={{ mb: 1.5 }}>{status}</Typography>}

      {hidden && (
        <Alert severity="info" sx={{ mb: 1.5 }}>{t('roommateListingHiddenLandlord')}</Alert>
      )}

      <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap' }}>
        {!isLookingForRoommate && (
          <Button size="small" variant="outlined" color="success" disabled={toggle.isPending} onClick={() => toggle.mutate(true)}>
            {t('roommateTurnOn')}
          </Button>
        )}
        {canTakeDown && (
          <Button size="small" variant="outlined" color="success" disabled={toggle.isPending} onClick={() => toggle.mutate(false)}>
            {t('roommateTurnOff')}
          </Button>
        )}
        {(listingIsActive || byTenant) && (
          <Button size="small" onClick={() => navigate(`/apartments/${apartmentId}`)}>
            {t(byTenant ? 'roommateViewPost' : 'roommateViewListing')}
          </Button>
        )}
      </Box>
      {toggle.isError && <Alert severity="error" sx={{ mt: 1.5 }}>{t('roommateUpdateFailed')}</Alert>}
    </Paper>
  );
};

export default TenancyRoommateWanted;
