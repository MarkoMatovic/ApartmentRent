import { describe, expect, it, vi, beforeEach } from 'vitest';
import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import ChatBackgroundDialog from './ChatBackgroundDialog';
import { CHAT_BACKGROUND_IDS, chatBackgroundStyle } from './chatBackgrounds';

const api = vi.hoisted(() => ({
  updateChatBackground: vi.fn(),
  updateUser: vi.fn(),
  addNotification: vi.fn(),
  user: { userId: 5, firstName: 'Ana', chatBackground: 'sky' as string | null },
}));

vi.mock('react-i18next', () => ({ useTranslation: () => ({ t: (k: string) => k }) }));
vi.mock('../../shared/api/usersApi', () => ({ usersApi: { updateChatBackground: api.updateChatBackground } }));
vi.mock('../../shared/context/AuthContext', () => ({ useAuth: () => ({ user: api.user, updateUser: api.updateUser }) }));
vi.mock('../../shared/context/NotificationContext', () => ({ useNotifications: () => ({ addNotification: api.addNotification }) }));

describe('ChatBackgroundDialog', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    api.user = { userId: 5, firstName: 'Ana', chatBackground: 'sky' };
  });

  it('shows the default and every background, with the saved one checked', () => {
    render(<ChatBackgroundDialog open onClose={vi.fn()} />);

    const radios = screen.getAllByRole('radio');
    expect(radios).toHaveLength(CHAT_BACKGROUND_IDS.length + 1);
    expect(screen.getByRole('radio', { name: 'backgrounds.sky' })).toHaveAttribute('aria-checked', 'true');
    expect(screen.getByRole('radio', { name: 'backgrounds.default' })).toHaveAttribute('aria-checked', 'false');
  });

  it('saves the picked background on the account and in the signed-in user', async () => {
    api.updateChatBackground.mockResolvedValue(undefined);
    const onClose = vi.fn();
    render(<ChatBackgroundDialog open onClose={onClose} />);

    fireEvent.click(screen.getByRole('radio', { name: 'backgrounds.homes' }));
    fireEvent.click(screen.getByRole('button', { name: 'save' }));

    await waitFor(() => expect(onClose).toHaveBeenCalled());
    expect(api.updateChatBackground).toHaveBeenCalledWith('homes');
    expect(api.updateUser).toHaveBeenCalledWith(expect.objectContaining({ userId: 5, chatBackground: 'homes' }));
  });

  it('sends null for the default', async () => {
    api.updateChatBackground.mockResolvedValue(undefined);
    render(<ChatBackgroundDialog open onClose={vi.fn()} />);

    fireEvent.click(screen.getByRole('radio', { name: 'backgrounds.default' }));
    fireEvent.click(screen.getByRole('button', { name: 'save' }));

    await waitFor(() => expect(api.updateChatBackground).toHaveBeenCalledWith(null));
  });

  it('keeps the old background and says so when saving fails', async () => {
    api.updateChatBackground.mockRejectedValue(new Error('network'));
    const onClose = vi.fn();
    render(<ChatBackgroundDialog open onClose={onClose} />);

    fireEvent.click(screen.getByRole('radio', { name: 'backgrounds.mint' }));
    fireEvent.click(screen.getByRole('button', { name: 'save' }));

    await waitFor(() => expect(api.addNotification).toHaveBeenCalledWith(expect.objectContaining({ type: 'error', title: 'backgroundNotSaved' })));
    expect(api.updateUser).not.toHaveBeenCalled();
    expect(onClose).not.toHaveBeenCalled();
  });

  it('does not call the server when nothing changed', async () => {
    const onClose = vi.fn();
    render(<ChatBackgroundDialog open onClose={onClose} />);

    fireEvent.click(screen.getByRole('button', { name: 'save' }));

    expect(onClose).toHaveBeenCalled();
    expect(api.updateChatBackground).not.toHaveBeenCalled();
  });
});

describe('chatBackgroundStyle', () => {
  it('has a light and a dark look for every background, and none for an unknown id', () => {
    for (const id of CHAT_BACKGROUND_IDS) {
      expect(chatBackgroundStyle(id, false)?.backgroundColor).toBeTruthy();
      expect(chatBackgroundStyle(id, true)?.backgroundColor).toBeTruthy();
    }
    expect(chatBackgroundStyle('neon', false)).toBeNull();
    expect(chatBackgroundStyle(null, true)).toBeNull();
  });
});
