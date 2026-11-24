import type { SyntheticEvent } from 'react';

/** Shown in place of a picture that could not be loaded. Served by the app itself. */
export const IMAGE_FALLBACK = `${import.meta.env.BASE_URL}image-unavailable.svg`;

/** `onError` for an <img>: swaps in the fallback once, so a missing fallback cannot loop. */
export function showImageFallback(event: SyntheticEvent<HTMLImageElement>): void {
  const img = event.currentTarget;
  if (img.dataset.fallback) return;
  img.dataset.fallback = 'true';
  img.src = IMAGE_FALLBACK;
}
