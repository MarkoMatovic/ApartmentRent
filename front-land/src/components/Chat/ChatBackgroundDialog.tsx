import React, { useEffect, useState } from 'react';
import {
  Box, Button, ButtonBase, Dialog, DialogActions, DialogContent, DialogTitle, Typography, useTheme,
} from '@mui/material';
import CheckIcon from '@mui/icons-material/Check';
import { useTranslation } from 'react-i18next';
import { useAuth } from '../../shared/context/AuthContext';
import { useNotifications } from '../../shared/context/NotificationContext';
import { usersApi } from '../../shared/api/usersApi';
import { getApiErrorMessage } from '../../shared/utils/apiError';
import { CHAT_BACKGROUND_IDS, chatBackgroundSx } from './chatBackgrounds';

interface Props {
  open: boolean;
  onClose: () => void;
}

/** Picks the background of the message area. It is saved on the account, so it follows the user to every device. */
const ChatBackgroundDialog: React.FC<Props> = ({ open, onClose }) => {
  const { t } = useTranslation('chat');
  const theme = useTheme();
  const isDark = theme.palette.mode === 'dark';
  const { user, updateUser } = useAuth();
  const { addNotification } = useNotifications();

  const current = user?.chatBackground ?? null;
  const [selected, setSelected] = useState<string | null>(current);
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (open) setSelected(current);
  }, [open, current]);

  const save = async () => {
    if (!user) return;
    if (selected === current) { onClose(); return; }
    setSaving(true);
    try {
      await usersApi.updateChatBackground(selected);
      updateUser({ ...user, chatBackground: selected });
      onClose();
    } catch (error) {
      addNotification({ title: t('backgroundNotSaved'), message: getApiErrorMessage(error, t), type: 'error' });
    } finally {
      setSaving(false);
    }
  };

  const options: (string | null)[] = [null, ...CHAT_BACKGROUND_IDS];

  return (
    <Dialog open={open} onClose={saving ? undefined : onClose} maxWidth="xs" fullWidth>
      <DialogTitle>{t('chatBackground')}</DialogTitle>
      <DialogContent>
        <Box
          role="radiogroup"
          aria-label={t('chatBackground')}
          sx={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(88px, 1fr))', gap: 1.5, pt: 0.5 }}
        >
          {options.map(id => {
            const isSelected = id === selected;
            const label = t(`backgrounds.${id ?? 'default'}`);
            return (
              <ButtonBase
                key={id ?? 'default'}
                role="radio"
                aria-checked={isSelected}
                aria-label={label}
                onClick={() => setSelected(id)}
                sx={{
                  flexDirection: 'column',
                  alignItems: 'stretch',
                  borderRadius: 2,
                  p: 0.5,
                  border: 2,
                  borderColor: isSelected ? 'primary.main' : 'divider',
                  '&:focus-visible': { outline: `2px solid ${theme.palette.primary.main}`, outlineOffset: 2 },
                }}
              >
                <Box
                  sx={{
                    ...chatBackgroundSx(id, isDark),
                    height: 64,
                    borderRadius: 1.5,
                    position: 'relative',
                    display: 'flex',
                    flexDirection: 'column',
                    justifyContent: 'center',
                    gap: 0.5,
                    px: 1,
                  }}
                >
                  {/* Two little bubbles so the tile shows how messages sit on it. */}
                  <Box sx={{ alignSelf: 'flex-start', width: '55%', height: 10, borderRadius: 5, bgcolor: isDark ? '#4b5563' : '#ffffff', boxShadow: 1 }} />
                  <Box sx={{ alignSelf: 'flex-end', width: '45%', height: 10, borderRadius: 5, bgcolor: '#0891b2' }} />
                  {isSelected && (
                    <CheckIcon
                      fontSize="small"
                      sx={{ position: 'absolute', top: 4, right: 4, color: 'primary.main', bgcolor: 'background.paper', borderRadius: '50%' }}
                    />
                  )}
                </Box>
                <Typography variant="caption" sx={{ mt: 0.5, textAlign: 'center' }}>{label}</Typography>
              </ButtonBase>
            );
          })}
        </Box>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose} disabled={saving}>{t('cancel')}</Button>
        <Button variant="contained" onClick={save} disabled={saving}>{t('save')}</Button>
      </DialogActions>
    </Dialog>
  );
};

export default ChatBackgroundDialog;
