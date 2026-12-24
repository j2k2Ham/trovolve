import { describe, expect, it } from 'vitest';
import { dayTitle, folderNote, homeNote, awaySaid, awayStops, nearestStop, noTrips, townName, tripCount, tripDates, tripLine } from '../../lib/trips';
import type { TownDto, TripDto } from '../../types';
import { photo } from '../fixtures';

const town = (more: Partial<TownDto> = {}): TownDto => ({ town: 'Bozeman', region: 'Montana', country: 'US', latitude: 45.68, longitude: -111.04, days: 0, ...more });
const trip = (more: Partial<TripDto> = {}): TripDto => ({
  id: 't1', name: 'Glacier National Park', folder: '2026-07 Glacier National Park', start: '2026-07-18', end: '2026-07-21', photos: 512, videos: 0,
  latitude: 48.68, longitude: -113.8, cover: photo(), folderMade: false, suggested: 'Glacier National Park', ...more,
});

describe('Trips\' words', () => {
  it('write when a trip was as the design does, within a month, across months, across years, or on one day', () => {
    expect(tripDates('2026-08-09', '2026-08-12')).toBe('Aug 9 – 12, 2026');
    expect(tripDates('2026-07-30', '2026-08-02')).toBe('Jul 30 – Aug 2, 2026');
    expect(tripDates('2025-12-30', '2026-01-02')).toBe('Dec 30, 2025 – Jan 2, 2026');
    expect(tripDates('2026-03-01', '2026-03-01')).toBe('Mar 1, 2026');
  });

  it('say photos and videos each by their own name', () => {
    expect(tripCount(388, 0)).toBe('388 photos');
    expect(tripCount(1, 0)).toBe('1 photo');
    expect(tripCount(515, 3)).toBe('512 photos and 3 videos');
    expect(tripCount(2, 1)).toBe('1 photo and 1 video');
    expect(tripCount(10, 10)).toBe('10 videos');
    expect(tripLine(trip({ photos: 1388 }))).toBe('Jul 18 – 21, 2026 · 1,388 photos');
  });

  it('name home with its region, or alone when the region is not known, and say how trips were found', () => {
    expect(townName(town())).toBe('Bozeman, Montana');
    expect(townName(town({ region: '' }))).toBe('Bozeman');
    expect(homeNote(town(), 30, 'miles')).toBe('Grouped by place and date from photos taken more than 30 miles from home in Bozeman, Montana.');
    expect([awaySaid(1, 'miles'), awaySaid(30, 'km'), awaySaid(50 / 1.609344, 'miles')]).toEqual(['1 mile', '48 km', '31 miles']);
    const miles = awayStops('miles'), km = awayStops('km');
    expect([30, 1, 480, 33].map(far => miles[nearestStop(far, miles)])).toEqual([30, 1, 500, 30]);
    // Said round in kilometers, and all within the 1 to 500 miles the service takes.
    expect([km[0], km[nearestStop(30, km)], km[km.length - 1]].map(far => awaySaid(far, 'km'))).toEqual(['2 km', '50 km', '800 km']);
    expect(km.every(far => far >= 1 && far <= 500)).toBe(true);
    expect(noTrips(30, 'km')).toContain('more than 48 km from home');
    expect(noTrips(30, 'miles')).toBe('No trips yet. A trip is at least 10 photos and videos taken more than 30 miles from home, with no more than two days between them.');
    expect(dayTitle(0, '2026-07-18')).toBe('Day 1 · Jul 18');
  });

  it('say where the folder goes once the computer has said, and otherwise by its name', () => {
    expect(folderNote(trip(), 'Studio iMac', 'Pictures/Trovolve', 'iPhone'))
      .toBe('Puts this trip’s copies in Pictures/Trovolve/2026-07 Glacier National Park. Nothing changes on this iPhone.');
    expect(folderNote(trip(), 'Studio iMac', null, 'phone'))
      .toBe('Puts this trip’s copies in a folder named 2026-07 Glacier National Park on Studio iMac. Nothing changes on this phone.');
  });
});
