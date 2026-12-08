import React, { useEffect, useRef, useState } from 'react';
import {
  Container,
  Typography,
  Box,
  Grid,
  Paper,
  Chip,
  Button,
  Divider,
  Card,
  CardContent,
  Alert,
} from '@mui/material';
import { useParams, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useQuery, useMutation } from '@tanstack/react-query';
import { apartmentsApi } from '../shared/api/apartments';
import { roommatesApi } from '../shared/api/roommates';
import { analyticsApi } from '../shared/api/analytics';
import { applicationsApi } from '../shared/api/applicationsApi';
import { reviewsApi } from '../shared/api/reviews';
import { useAuth } from '../shared/context/AuthContext';
import ApartmentMap from '../components/Map/ApartmentMap';
import RoommateCard from '../components/Roommate/RoommateCard';
import ApartmentImageGallery from '../components/Apartment/ApartmentImageGallery';
import ReviewsSection from '../components/Review/ReviewsSection';
import StarRating from '../components/Review/StarRating';
import {
  LocationOn as LocationIcon,
  Euro as EuroIcon,
  Bed as BedIcon,
  SquareFoot as SquareFootIcon,
  Phone as PhoneIcon,
  Email as EmailIcon,
  Chat as ChatIcon,
  Person as PersonIcon,
  CalendarToday as CalendarIcon,
  Bookmark as BookmarkIcon,
  BookmarkBorder as BookmarkBorderIcon,
} from '@mui/icons-material';
import ApplicationModal from '../components/Applications/ApplicationModal';
import AppointmentModal from '../components/Appointments/AppointmentModal';
import LandlordProfileModal from '../components/Modals/LandlordProfileModal';
import ShareWithRoommateButton from '../components/Apartment/ShareWithRoommateButton';
import RoommateWantedNotice from '../components/Apartment/RoommateWantedNotice';
import AccountCircleIcon from '@mui/icons-material/AccountCircle';

const ApartmentDetailPage: React.FC = () => {
  const { t } = useTranslation(['common', 'apartments']);
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { user } = useAuth();
  const [openApplyModal, setOpenApplyModal] = useState(false);
  const [openAppointmentModal, setOpenAppointmentModal] = useState(false);
  const [openProfileModal, setOpenProfileModal] = useState(false);
  const [isFavorited, setIsFavorited] = useState(false);

  const { data: apartment, isLoading } = useQuery({
    queryKey: ['apartment', id],
    queryFn: () => apartmentsApi.getById(Number(id)),
    enabled: !!id,
  });

  const { data: roommatesLookingForThisApartment } = useQuery({
    queryKey: ['roommates', 'apartment', id],
    queryFn: () => roommatesApi.getAll({ apartmentId: Number(id) }),
    enabled: !!id,
  });

  // Check if user has approved application for this apartment
  const { data: approvalStatus } = useQuery({
    queryKey: ['application-approval', id],
    queryFn: () => applicationsApi.checkApprovalStatus(Number(id)),
    enabled: !!id && !!user,
    retry: false,
  });

  const favoriteMutation = useMutation({
    mutationFn: () => {
      if (!user) throw new Error('Must be logged in to save favorites');
      return reviewsApi.createFavorite(user.userId, Number(id));
    },
    onSuccess: () => setIsFavorited(true),
    onError: () => {}, // silently ignore — button is hidden when not logged in
  });

  // Track view only once per navigation, and only after the apartment is confirmed
  // to exist. Using a ref prevents double-tracking if React Query re-fetches the data.
  const viewTrackedRef = useRef<string | null>(null);
  useEffect(() => {
    if (id && apartment && viewTrackedRef.current !== id) {
      viewTrackedRef.current = id;
      analyticsApi.trackEvent('ApartmentView', 'Listings', Number(id), 'Apartment');
    }
  }, [id, apartment]);

  // The browser tab and shared links show the listing, not the generic site title.
  // (The server already puts the same title into the HTML for search engines.)
  useEffect(() => {
    if (apartment?.title) document.title = `${apartment.title} | TuRentaj`;
  }, [apartment?.title]);

  if (isLoading) {
    return (
      <Container maxWidth="lg" sx={{ py: 4 }}>
        <Typography>{t('common:loading')}</Typography>
      </Container>
    );
  }

  if (!apartment) {
    return (
      <Container maxWidth="lg" sx={{ py: 4 }}>
        <Typography>{t('apartments:notFound')}</Typography>
      </Container>
    );
  }

  const hasLocation = apartment.latitude && apartment.longitude;
  // A tenant who lives there is looking for a roommate: the apartment is rented, not offered, so the page
  // has no applying, viewings or contacting the landlord; messages go to the tenant.
  const roommatePost = apartment.isLookingForRoommate === true && apartment.roommateSoughtByTenant === true;
  const roommateNotice = (
    <RoommateWantedNotice
      apartment={apartment}
      interestedCount={roommatesLookingForThisApartment?.length ?? 0}
    />
  );

  return (
    <Container maxWidth="lg" sx={{ py: 4 }}>
      <Typography variant="h4" component="h1" gutterBottom>
        {apartment.title}
      </Typography>

      {/* Landlord Info */}
      {apartment.landlordName && (
        <Box display="flex" alignItems="center" gap={1} mb={2}>
          <PersonIcon fontSize="small" color="action" />
          <Typography variant="body2" color="text.secondary">
            {t('apartments:listedBy', { name: apartment.landlordName })}
          </Typography>
          {apartment.landlordId && (
            <Button
              size="small"
              startIcon={<AccountCircleIcon />}
              onClick={() => setOpenProfileModal(true)}
              sx={{ ml: 1 }}
            >
              {t('apartments:viewProfile')}
            </Button>
          )}
        </Box>
      )}

      <Box sx={{ display: 'flex', alignItems: 'center', gap: 2, flexWrap: 'wrap', mb: 2 }}>
        <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
          <LocationIcon color="action" />
          <Typography variant="h6" color="text.secondary">
            {apartment.address}, {apartment.city}
          </Typography>
        </Box>

        {apartment.averageRating !== undefined && apartment.reviewCount !== undefined && apartment.reviewCount > 0 && (
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
            <StarRating rating={apartment.averageRating} size="medium" showNumber />
            <Typography variant="body2" color="text.secondary">
              ({t('reviews:reviewCount', { count: apartment.reviewCount })})
            </Typography>
          </Box>
        )}
      </Box>

      {roommatePost && (
        <Alert severity="success" sx={{ mb: 2 }}>
          {t('apartments:roommatePostBanner', { name: apartment.roommateSoughtByName ?? '' })}
        </Alert>
      )}

      <Typography variant="h5" color="primary" sx={{ mb: 3 }}>
        <EuroIcon sx={{ verticalAlign: 'middle', mr: 1 }} />
        {apartment.rent}/mo
      </Typography>

      {/* Image Gallery */}
      <Box sx={{ mb: 4 }}>
        <ApartmentImageGallery
          images={apartment.apartmentImages || []}
          title={apartment.title}
          isLookingForRoommate={apartment.isLookingForRoommate === true}
        />
      </Box>

      <Grid container spacing={3}>
        <Grid item xs={12} md={8}>
          {/* Description */}
          <Paper sx={{ p: 3, mb: 3 }}>
            <Typography variant="h6" gutterBottom>
              {t('apartments:description')}
            </Typography>
            <Typography variant="body1" paragraph>
              {apartment.description || t('apartments:descriptionUnavailable')}
            </Typography>
          </Paper>

          {/* Map */}
          {hasLocation && (
            <Paper sx={{ p: 3, mb: 3 }}>
              <Typography variant="h6" gutterBottom>
                {t('apartments:location')}
              </Typography>
              <ApartmentMap
                latitude={apartment.latitude!}
                longitude={apartment.longitude!}
                address={apartment.address}
              />
            </Paper>
          )}

          {/* Cimeri koji traže sobu u ovom stanu */}
          {roommatesLookingForThisApartment && roommatesLookingForThisApartment.length > 0 && (
            <Paper sx={{ p: 3, mb: 3, borderRadius: 3, border: 1, borderColor: 'divider' }}>
              <Box sx={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', mb: 2 }}>
                <Box>
                  <Typography variant="h6" fontWeight="bold">
                    🙋 {t('apartments:interestedRoommates')}
                  </Typography>
                  <Typography variant="body2" color="text.secondary">
                    {t('apartments:roommatesLookingCount', { count: roommatesLookingForThisApartment.length })}
                  </Typography>
                </Box>
                <Button variant="outlined" size="small"
                  onClick={() => navigate(`/roommates?apartmentId=${id}`)}>
                  {t('apartments:showAllInterested')}
                </Button>
              </Box>
              <Grid container spacing={2}>
                {roommatesLookingForThisApartment.slice(0, 3).map(roommate => (
                  <Grid item xs={12} sm={6} md={4} key={roommate.userId}>
                    <RoommateCard roommate={roommate} />
                  </Grid>
                ))}
              </Grid>
            </Paper>
          )}

          {/* Details */}
          <Paper sx={{ p: 3 }}>
            <Typography variant="h6" gutterBottom>
              {t('apartments:details')}
            </Typography>
            <Grid container spacing={2}>
              <Grid item xs={6} sm={4}>
                <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
                  <BedIcon color="action" />
                  <Typography variant="body2">
                    {apartment.numberOfRooms} {t('apartments:rooms')}
                  </Typography>
                </Box>
              </Grid>
              {apartment.sizeSquareMeters && (
                <Grid item xs={6} sm={4}>
                  <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
                    <SquareFootIcon color="action" />
                    <Typography variant="body2">
                      {apartment.sizeSquareMeters} m²
                    </Typography>
                  </Box>
                </Grid>
              )}
            </Grid>

            <Divider sx={{ my: 2 }} />

            <Typography variant="subtitle2" gutterBottom>
              {t('apartments:features')}
            </Typography>
            <Box sx={{ display: 'flex', gap: 1, flexWrap: 'wrap', mt: 1 }}>
              {apartment.isFurnished && (
                <Chip label={t('apartments:furnished')} size="small" />
              )}
              {apartment.hasParking && (
                <Chip label={t('apartments:parking')} size="small" />
              )}
              {apartment.hasBalcony && (
                <Chip label={t('apartments:balcony')} size="small" />
              )}
              {apartment.hasElevator && (
                <Chip label={t('apartments:elevator')} size="small" />
              )}
              {apartment.hasInternet && (
                <Chip label={t('apartments:internet')} size="small" />
              )}
              {apartment.hasAirCondition && (
                <Chip label={t('apartments:airCondition')} size="small" />
              )}
              {apartment.isPetFriendly && (
                <Chip label={t('apartments:petFriendly')} size="small" color="success" />
              )}
              {apartment.isSmokingAllowed && (
                <Chip label={t('apartments:smokingAllowed')} size="small" />
              )}
            </Box>
          </Paper>

          {/* Reviews Section */}
          <Paper sx={{ p: 3, mt: 3 }}>
            <ReviewsSection apartmentId={Number(id)} />
          </Paper>
        </Grid>

        <Grid item xs={12} md={4}>
          <Card sx={{ position: 'sticky', top: 100 }}>
            <CardContent>
              <Typography variant="h6" gutterBottom>
                {roommatePost ? t('apartments:rentWholeApartment') : t('apartments:rent')}
              </Typography>
              <Typography variant="h4" color="primary" gutterBottom>
                €{apartment.rent}/mo
              </Typography>
              {apartment.rentIncludeUtilities && (
                <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
                  {t('apartments:utilitiesIncluded')}
                </Typography>
              )}

              <Divider sx={{ my: 2 }} />

              {roommatePost && roommateNotice}

              {!roommatePost && (<>
              {/* Landlord Info */}
              {apartment.landlordName && (
                <Box sx={{ mb: 2 }}>
                  <Typography variant="subtitle2" color="text.secondary" gutterBottom>
                    {t('apartments:landlord', { defaultValue: 'Landlord' })}
                  </Typography>
                  <Box sx={{ display: 'flex', alignItems: 'center', gap: 1 }}>
                    <PersonIcon color="action" />
                    <Typography variant="body1">{apartment.landlordName}</Typography>
                  </Box>
                </Box>
              )}

              {/* Contact Options */}
              <Typography variant="subtitle2" color="text.secondary" gutterBottom>
                {t('apartments:contactOptions', { defaultValue: 'Contact Options' })}
              </Typography>

              {/* Phone - display only */}
              {apartment.contactPhone && (
                <Box sx={{ mt: 1, p: 1.5, border: 1, borderColor: 'divider', borderRadius: 1, display: 'flex', alignItems: 'center', gap: 1 }}>
                  <PhoneIcon color="action" />
                  <Typography variant="body1" sx={{ fontWeight: 500 }}>
                    {apartment.contactPhone}
                  </Typography>
                </Box>
              )}

              {/* Email */}
              {apartment.landlordEmail && (
                <Button
                  fullWidth
                  variant="outlined"
                  color="primary"
                  size="large"
                  startIcon={<EmailIcon />}
                  sx={{ mt: 1 }}
                  href={`mailto:${apartment.landlordEmail}?subject=${encodeURIComponent(t('apartments:emailSubject', { defaultValue: 'Inquiry about: ' }) + apartment.title)}`}
                >
                  {t('apartments:sendEmail', { defaultValue: 'Send Email' })}
                </Button>
              )}

              {/* Chat */}
              <Button
                fullWidth
                variant="contained"
                color="secondary"
                size="large"
                startIcon={<ChatIcon />}
                sx={{ mt: 1 }}
                onClick={() => {
                  if (apartment.landlordId) {
                    // Track contact click
                    analyticsApi.trackEvent(
                      'ContactClick',
                      'Listings',
                      Number(id),
                      'Apartment'
                    );
                    // The chat opens with a message about this listing already typed in, so the landlord
                    // knows which apartment the question is about.
                    navigate(`/chat?userId=${apartment.landlordId}&apartmentTitle=${encodeURIComponent(apartment.title ?? '')}`);
                  }
                }}
                disabled={!apartment.landlordId}
              >
                {t('apartments:sendMessage', { defaultValue: 'Send Message' })}
              </Button>

              {/* Schedule Viewing Button */}
              <Button
                fullWidth
                variant="outlined"
                color="primary"
                size="large"
                startIcon={<CalendarIcon />}
                sx={{ mt: 1 }}
                onClick={() => setOpenAppointmentModal(true)}
                disabled={!approvalStatus?.hasApprovedApplication}
              >
                {t('apartments:scheduleViewing', { defaultValue: 'Schedule Viewing' })}
              </Button>

              {/* Show message if application not approved */}
              {!approvalStatus?.hasApprovedApplication && (
                <Typography variant="caption" color="text.secondary" sx={{ mt: 1, display: 'block', textAlign: 'center' }}>
                  {approvalStatus?.applicationStatus === 'Pending'
                    ? t('apartments:applicationPending', { defaultValue: 'Your application is pending approval' })
                    : t('apartments:applyFirst', { defaultValue: 'Apply for this apartment to schedule a viewing' })
                  }
                </Typography>
              )}

              {/* Apply Button — only for logged-in users */}
              {user && (
                <Button
                  fullWidth
                  variant="contained"
                  color="primary"
                  size="large"
                  sx={{ mt: 1 }}
                  onClick={() => setOpenApplyModal(true)}
                >
                  {t('apartments:applyForApartment')}
                </Button>
              )}
              </>)}

              {/* Save to Favorites */}
              {user && (
                <Button
                  fullWidth
                  variant="outlined"
                  size="large"
                  startIcon={isFavorited ? <BookmarkIcon /> : <BookmarkBorderIcon />}
                  sx={{ mt: 1 }}
                  onClick={() => { if (!isFavorited) favoriteMutation.mutate(); }}
                  disabled={isFavorited || favoriteMutation.isPending}
                >
                  {isFavorited
                    ? t('apartments:savedToFavorites', { defaultValue: 'Saved to Favorites' })
                    : t('apartments:saveToFavorites', { defaultValue: 'Save to Favorites' })}
                </Button>
              )}

              {/* Send to roommate: only shown to someone who has a confirmed roommate */}
              {user && <ShareWithRoommateButton apartmentId={Number(id)} />}

              {!roommatePost && (<>
              <ApplicationModal
                open={openApplyModal}
                onClose={() => setOpenApplyModal(false)}
                apartmentId={Number(id)}
                apartmentTitle={apartment.title}
              />

              <AppointmentModal
                open={openAppointmentModal}
                onClose={() => setOpenAppointmentModal(false)}
                apartmentId={Number(id)}
                apartmentTitle={apartment.title}
              />

              {roommateNotice}
              </>)}
            </CardContent>
          </Card>
        </Grid>
      </Grid>

      {/* Landlord Profile Modal */}
      {apartment.landlordId && (
        <LandlordProfileModal
          open={openProfileModal}
          onClose={() => setOpenProfileModal(false)}
          userId={apartment.landlordId}
        />
      )}
    </Container>
  );
};

export default ApartmentDetailPage;

