import { describe, expect, it } from 'vitest';
import { roommateBadgeSx } from './roommateBadge';

describe('roommateBadgeSx', () => {
  it('pulses, but stands still for people who asked for less motion', () => {
    expect(roommateBadgeSx.animation).toMatch(/infinite/);
    expect(roommateBadgeSx['@media (prefers-reduced-motion: reduce)']).toEqual({ animation: 'none' });
  });
});
