/**
 * The "roommate wanted" badge gently pulses to catch the eye, except for people who asked their phone or
 * computer for less motion: for them it stays still.
 */
export const roommateBadgeSx = {
  bgcolor: 'success.main',
  color: 'white',
  fontWeight: 600,
  animation: 'roommateBadgePulse 2s ease-in-out infinite',
  '@keyframes roommateBadgePulse': {
    '0%, 100%': { opacity: 1 },
    '50%': { opacity: 0.6 },
  },
  '@media (prefers-reduced-motion: reduce)': {
    animation: 'none',
  },
} as const;
