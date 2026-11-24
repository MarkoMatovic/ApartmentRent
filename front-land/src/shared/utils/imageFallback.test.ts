import { describe, expect, it } from 'vitest';
import type { SyntheticEvent } from 'react';
import { IMAGE_FALLBACK, showImageFallback } from './imageFallback';

const failOn = (img: HTMLImageElement) => showImageFallback({ currentTarget: img } as SyntheticEvent<HTMLImageElement>);

describe('showImageFallback', () => {
  it('shows the picture from the app itself when a photo does not load', () => {
    const img = document.createElement('img');
    img.src = 'https://broken.example/photo.jpg';

    failOn(img);

    expect(img.getAttribute('src')).toBe(IMAGE_FALLBACK);
    expect(IMAGE_FALLBACK).toMatch(/image-unavailable\.svg$/);
  });

  it('does not keep retrying when the fallback itself fails', () => {
    const img = document.createElement('img');
    failOn(img);
    img.src = 'changed-by-something-else';

    failOn(img);

    expect(img.getAttribute('src')).toBe('changed-by-something-else');
  });
});
