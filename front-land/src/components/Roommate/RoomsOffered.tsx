import React from 'react';
import { Box, Card, CardActionArea, CardContent, CardMedia, Chip, Grid, Typography } from '@mui/material';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { apartmentsApi } from '../../shared/api/apartments';
import { IMAGE_FALLBACK, showImageFallback } from '../../shared/utils/imageFallback';

interface Props {
  /** The city typed in the roommate search; empty shows every city. */
  city?: string;
}

const LIMIT = 8;

/**
 * Apartments where somebody is looking for a roommate: a tenant who lives there (the apartment is rented,
 * not offered again) or the landlord. Shown above the roommate profiles.
 */
const RoomsOffered: React.FC<Props> = ({ city }) => {
  const { t } = useTranslation('roommates');
  const navigate = useNavigate();
  const place = city?.trim() || undefined;

  const { data } = useQuery({
    queryKey: ['apartments', 'rooms-offered', place],
    queryFn: () => apartmentsApi.getAll({ isLookingForRoommate: true, city: place, page: 1, pageSize: LIMIT }),
  });

  const rooms = data?.items ?? [];
  if (rooms.length === 0) return null;

  return (
    <Box component="section" aria-labelledby="rooms-offered-title" sx={{ mb: 4 }}>
      <Typography id="rooms-offered-title" variant="h6" component="h2" fontWeight={700}>
        {t('roomsOfferedTitle')}
      </Typography>
      <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>{t('roomsOfferedHint')}</Typography>
      <Grid container spacing={2}>
        {rooms.map(room => {
          const image = room.apartmentImages?.[0];
          return (
            <Grid item xs={12} sm={6} md={3} key={room.apartmentId}>
              <Card variant="outlined" sx={{ height: '100%', borderRadius: 3 }}>
                <CardActionArea onClick={() => navigate(`/apartments/${room.apartmentId}`)} sx={{ height: '100%' }}>
                  <CardMedia
                    component="img"
                    height="140"
                    image={image ? image.thumbnailUrl || image.imageUrl : IMAGE_FALLBACK}
                    alt=""
                    onError={showImageFallback}
                  />
                  <CardContent>
                    <Chip
                      size="small"
                      color="success"
                      label={t(room.roommateSoughtByTenant ? 'roomsOfferedByTenant' : 'roomsOfferedByLandlord')}
                      sx={{ mb: 1 }}
                    />
                    <Typography variant="subtitle1" fontWeight={700} noWrap>{room.title}</Typography>
                    <Typography variant="body2" color="text.secondary" noWrap>{room.city}</Typography>
                  </CardContent>
                </CardActionArea>
              </Card>
            </Grid>
          );
        })}
      </Grid>
    </Box>
  );
};

export default RoomsOffered;
