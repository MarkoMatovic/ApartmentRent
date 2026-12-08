import React from 'react';
import { Box, Button, Typography } from '@mui/material';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';

/** Shown when a signed-in user opens a page their account cannot use (e.g. administration). */
const UnauthorizedPage: React.FC = () => {
  const { t } = useTranslation('common');
  const navigate = useNavigate();

  return (
    <Box sx={{ display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', minHeight: '60vh', gap: 2, textAlign: 'center', px: 2 }}>
      <Typography variant="h5" component="h1">{t('accessDenied')}</Typography>
      <Typography color="text.secondary">{t('accessDeniedText')}</Typography>
      <Button variant="outlined" onClick={() => navigate(-1)}>{t('goBack')}</Button>
    </Box>
  );
};

export default UnauthorizedPage;
