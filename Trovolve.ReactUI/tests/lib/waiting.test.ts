import { describe, expect, it } from 'vitest';
import { HEVC_IN_STORE, namedWith, notYetSaid, readSaid, stoppedEarly, waitingLine, whyNotShown } from '../../lib/waiting';

describe('waitingLine', () => {
  it.each([
    [212, 'hevcVideoExtensions', '212 iPhone photos are waiting for HEVC Video Extensions.', true, 'Read them now'],
    [1, 'hevcVideoExtensions', '1 iPhone photo is waiting for HEVC Video Extensions.', true, 'Read it now'],
    [1240, null, '1,240 iPhone photos can be read now.', false, 'Read them now'],
    [1, null, '1 iPhone photo can be read now.', false, 'Read it now'],
    [2, 'mediaFeaturePack', '2 iPhone photos are waiting for HEVC Video Extensions. This edition of Windows needs its Media Feature Pack first: add it in Windows Settings, under Optional features, then restart.', false, undefined],
    [2, 'trovolveOpenedAgain', '2 iPhone photos are waiting for HEVC Video Extensions, which are installed now. Close Trovolve and open it again to read them.', false, undefined],
    [1, 'trovolveOpenedAgain', '1 iPhone photo is waiting for HEVC Video Extensions, which are installed now. Close Trovolve and open it again to read it.', false, undefined],
  ] as const)('says how many wait, for what, and what to do (%i, %s)', (count, needs, says, store, read) => {
    expect(waitingLine({ reason: 'hevc', count, needs }, 'computer')).toEqual({ says, store, read });
  });

  it.each([
    ['camera', 12, 'phone', "12 photos from a camera can't be read on this phone. Exact copies of them are still found."],
    ['camera', 1, 'iPhone', "1 photo from a camera can't be read on this iPhone. Exact copies of it are still found."],
    ['hdr', 3, 'tablet', "3 HDR photos can't be read on this tablet. Exact copies of them are still found."],
    ['hdr', 1, 'iPad', "1 HDR photo can't be read on this iPad. Exact copies of it are still found."],
    ['tiff', 1240, 'phone', "1,240 TIFF pictures can't be read on this phone. Exact copies of them are still found."],
    ['tiff', 1, 'phone', "1 TIFF picture can't be read on this phone. Exact copies of it are still found."],
  ] as const)('says of those a phone never reads how many, of which kind, and that nothing can be done there (%s, %i)', (reason, count, device, says) => {
    expect(waitingLine({ reason, count, needs: null }, device)).toEqual({ says, store: false });
  });

  it('opens the extension in the Store app', () => {
    expect(HEVC_IN_STORE).toBe('ms-windows-store://pdp/?ProductId=9NMZLZ57R3T7');
  });
});

describe('notYetSaid', () => {
  it.each([
    ['hevcVideoExtensions', 'HEVC Video Extensions are not installed yet, so nothing was read. Get them from the Microsoft Store, then try again.'],
    ['mediaFeaturePack', 'This edition of Windows still needs its Media Feature Pack, so nothing was read. Add it in Windows Settings, under Optional features, then restart.'],
    ['trovolveOpenedAgain', 'HEVC Video Extensions are installed, but Windows gives them to Trovolve only once it is opened again. Close Trovolve and open it again.'],
  ] as const)('says what is still to do (%s)', (needs, says) => {
    expect(notYetSaid(needs)).toBe(says);
  });
});

describe('readSaid', () => {
  it.each([
    [1240, 1240, 1240, '1,240 iPhone photos read.'],
    [1, 1, 1, '1 iPhone photo read.'],
    [212, 212, 200, '200 iPhone photos read. 12 could not be, or have moved since the last scan. Scan again to find any that moved.'],
    [2, 2, 1, '1 iPhone photo read. 1 could not be, or has moved since the last scan. Scan again to find any that moved.'],
    [0, 0, 0, 'No iPhone photos were read.'],
  ])('says how many of %i, %i gone through and %i read', (total, processed, picturesRead, says) => {
    expect(readSaid({ primaryTotal: total, primaryProcessed: processed, secondaryTotal: 0, secondaryProcessed: 0, picturesRead })).toBe(says);
  });

  it('says of one stopped how many still wait as they are counted now, one passed over among them, or nothing of them when they could not be', () => {
    const progress = { primaryTotal: 212, primaryProcessed: 46, secondaryTotal: 0, secondaryProcessed: 0, picturesRead: 45 };
    expect(stoppedEarly(progress)).toBe(true);
    expect(readSaid(progress, 1167)).toBe('Stopped. 45 iPhone photos read, 1,167 still waiting.');
    expect(readSaid(progress)).toBe('Stopped. 45 iPhone photos read.');
    expect(stoppedEarly({ ...progress, primaryProcessed: 212 })).toBe(false);
  });

  it('counts both folders', () => {
    expect(readSaid({ primaryTotal: 2, primaryProcessed: 2, secondaryTotal: 3, secondaryProcessed: 3, picturesRead: 5 })).toBe('5 iPhone photos read.');
  });
});

describe('namedWith', () => {
  it('says in a button\'s name why its picture does not show, only while it waits', () => {
    expect(namedWith('Compare IMG_1.HEIC', { waiting: 'hevc' }, 'computer')).toBe('Compare IMG_1.HEIC. Waiting for HEVC Video Extensions');
    expect(namedWith('Compare IMG_1.HEIC', { waiting: null }, 'computer')).toBe('Compare IMG_1.HEIC');
    expect(namedWith('DSC1.HIF', { waiting: 'camera' }, 'iPhone')).toBe("DSC1.HIF. This HEIF photo can't be read on this iPhone");
  });
});

describe('whyNotShown', () => {
  it('says why a picture does not show, in full and in one word that is part of it', () => {
    expect(whyNotShown('hevc', 'computer')).toEqual({ full: 'Waiting for HEVC Video Extensions', short: 'HEVC' });
    expect(whyNotShown('camera', 'phone')).toEqual({ full: "This HEIF photo can't be read on this phone", short: 'HEIF' });
    expect(whyNotShown('hdr', 'iPad')).toEqual({ full: "This HDR photo can't be read on this iPad", short: 'HDR' });
    expect(whyNotShown('tiff', 'tablet')).toEqual({ full: "This TIFF picture can't be read on this tablet", short: 'TIFF' });
  });
});
