import { describe, expect, it } from 'vitest';
import { HEVC_IN_STORE, namedWith, waitingLine } from '../../lib/waiting';

describe('waitingLine', () => {
  it.each([
    [212, 'hevcVideoExtensions', '212 iPhone photos are waiting for HEVC Video Extensions.', 'store'],
    [1, 'hevcVideoExtensions', '1 iPhone photo is waiting for HEVC Video Extensions.', 'store'],
    [1240, null, '1,240 iPhone photos can be read now. Scan again to read them.', 'scan'],
    [1, null, '1 iPhone photo can be read now. Scan again to read it.', 'scan'],
    [2, 'mediaFeaturePack', '2 iPhone photos are waiting for HEVC Video Extensions. This edition of Windows needs its Media Feature Pack first: add it in Windows Settings, under Optional features, then restart.', undefined],
  ] as const)('says how many wait, for what, and what to do (%i, %s)', (count, needs, says, offers) => {
    expect(waitingLine({ reason: 'hevc', count, needs })).toEqual({ says, offers });
  });

  it('opens the extension in the Store app', () => {
    expect(HEVC_IN_STORE).toBe('ms-windows-store://pdp/?ProductId=9NMZLZ57R3T7');
  });
});

describe('namedWith', () => {
  it('says in a button\'s name why its picture does not show, only while it waits', () => {
    expect(namedWith('Compare IMG_1.HEIC', { waiting: 'hevc' })).toBe('Compare IMG_1.HEIC. Waiting for HEVC Video Extensions');
    expect(namedWith('Compare IMG_1.HEIC', { waiting: null })).toBe('Compare IMG_1.HEIC');
  });
});
