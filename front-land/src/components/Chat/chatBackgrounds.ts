/**
 * Chat backgrounds a user can pick (saved on the account). Kept in step with
 * LandlordApp/Helpers/AppConstants.cs → ChatBackgrounds, which refuses ids it does not know.
 *
 * Everything is drawn with CSS gradients and small inline SVGs: no image files to load, and both
 * light and dark stay pale enough that the date dividers and the "N unread" line remain readable.
 */

export interface ChatBackgroundStyle {
  backgroundColor: string;
  backgroundImage?: string;
  backgroundSize?: string;
  /** Patterns move with the messages; gradients stay put behind them. */
  backgroundAttachment?: 'local' | 'scroll';
}

interface ChatBackgroundDef {
  id: string;
  light: ChatBackgroundStyle;
  dark: ChatBackgroundStyle;
}

const svg = (body: string, size: number) =>
  `url("data:image/svg+xml,${encodeURIComponent(
    `<svg xmlns='http://www.w3.org/2000/svg' width='${size}' height='${size}' viewBox='0 0 ${size} ${size}'>${body}</svg>`,
  )}")`;

/** A small house outline, repeated with a second one offset so the pattern does not look like a grid. */
const houses = (stroke: string) =>
  svg(
    `<g fill='none' stroke='${stroke}' stroke-width='1.5' stroke-linejoin='round'>` +
      `<path d='M10 26 L22 15 L34 26 M13 24 V36 H31 V24 M20 36 V29 H24 V36'/>` +
      `<path d='M50 66 L62 55 L74 66 M53 64 V76 H71 V64 M60 76 V69 H64 V76'/>` +
    `</g>`,
    80,
  );

const dots = (color: string) => `radial-gradient(${color} 1.2px, transparent 1.6px)`;

export const CHAT_BACKGROUNDS: readonly ChatBackgroundDef[] = [
  {
    id: 'sky',
    light: { backgroundColor: '#f0f9ff', backgroundImage: 'linear-gradient(180deg, #e0f2fe 0%, #f8fafc 100%)' },
    dark: { backgroundColor: '#0f172a', backgroundImage: 'linear-gradient(180deg, #0c2236 0%, #0f172a 100%)' },
  },
  {
    id: 'mint',
    light: { backgroundColor: '#f0fdfa', backgroundImage: 'linear-gradient(160deg, #dcfce7 0%, #f0fdfa 100%)' },
    dark: { backgroundColor: '#0f172a', backgroundImage: 'linear-gradient(160deg, #0b2620 0%, #0f172a 100%)' },
  },
  {
    id: 'sand',
    light: { backgroundColor: '#fffbeb', backgroundImage: 'linear-gradient(160deg, #fdf2e3 0%, #fffbeb 100%)' },
    dark: { backgroundColor: '#1c1917', backgroundImage: 'linear-gradient(160deg, #2a2118 0%, #1c1917 100%)' },
  },
  {
    id: 'lavender',
    light: { backgroundColor: '#faf5ff', backgroundImage: 'linear-gradient(160deg, #ede9fe 0%, #fdf4ff 100%)' },
    dark: { backgroundColor: '#17142b', backgroundImage: 'linear-gradient(160deg, #221a3d 0%, #17142b 100%)' },
  },
  {
    id: 'dots',
    light: { backgroundColor: '#f8fafc', backgroundImage: dots('rgba(8, 145, 178, 0.18)'), backgroundSize: '18px 18px', backgroundAttachment: 'local' },
    dark: { backgroundColor: '#0f172a', backgroundImage: dots('rgba(148, 163, 184, 0.14)'), backgroundSize: '18px 18px', backgroundAttachment: 'local' },
  },
  {
    id: 'homes',
    light: { backgroundColor: '#f0fdfa', backgroundImage: houses('rgba(13, 148, 136, 0.16)'), backgroundSize: '80px 80px', backgroundAttachment: 'local' },
    dark: { backgroundColor: '#0f172a', backgroundImage: houses('rgba(94, 234, 212, 0.09)'), backgroundSize: '80px 80px', backgroundAttachment: 'local' },
  },
];

export const CHAT_BACKGROUND_IDS = CHAT_BACKGROUNDS.map(b => b.id);

/** The chosen background, or null for the default (or for an id that is no longer offered). */
export const chatBackgroundStyle = (id: string | null | undefined, isDark: boolean): ChatBackgroundStyle | null => {
  const found = CHAT_BACKGROUNDS.find(b => b.id === id);
  return found ? (isDark ? found.dark : found.light) : null;
};

/** sx for a message area: the chosen background, or the plain default the chat always had. */
export const chatBackgroundSx = (id: string | null | undefined, isDark: boolean) =>
  chatBackgroundStyle(id, isDark) ?? { bgcolor: isDark ? 'background.default' : '#f8fafc' };
