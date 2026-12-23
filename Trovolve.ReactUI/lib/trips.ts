import type { TownDto, TripDto } from '../types';
import { KM_PER_MILE, kmPer, longDistance, type DistanceUnit } from './distance';

const SHORT_MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

// A day written "2026-07-18", as its parts.
const parts = (day: string) => day.split('-').map(Number) as [number, number, number];

/**
 * When a trip was, as the design writes it: "Aug 9 – 12, 2026", "Jul 30 – Aug 2, 2026", "Dec 30, 2025 – Jan 2, 2026",
 * or "Mar 1, 2026" for a day.
 */
export function tripDates(start: string, end: string): string {
  const [y1, m1, d1] = parts(start), [y2, m2, d2] = parts(end);
  const first = `${SHORT_MONTHS[m1 - 1]} ${d1}`;
  if (y1 !== y2) return `${first}, ${y1} – ${SHORT_MONTHS[m2 - 1]} ${d2}, ${y2}`;
  if (m1 !== m2) return `${first} – ${SHORT_MONTHS[m2 - 1]} ${d2}, ${y2}`;
  return d1 === d2 ? `${first}, ${y1}` : `${first} – ${d2}, ${y1}`;
}

/** A trip's photos and videos, each by its own name: "388 photos", "512 photos and 3 videos", "10 videos". */
export function tripCount(photos: number, videos: number): string {
  const said = (n: number, one: string) => `${n.toLocaleString()} ${one}${n === 1 ? '' : 's'}`;
  const pictures = photos - videos;
  if (videos === 0) return said(pictures, 'photo');
  return pictures === 0 ? said(videos, 'video') : `${said(pictures, 'photo')} and ${said(videos, 'video')}`;
}

/** A trip's line under its name: "Aug 9 – 12, 2026 · 388 photos". */
export const tripLine = (t: TripDto) => `${tripDates(t.start, t.end)} · ${tripCount(t.photos, t.videos)}`;

/** A town as people say it: "Bozeman, Montana", or the town alone when its region is not known. */
export const townName = (t: TownDto) => (t.region ? `${t.town}, ${t.region}` : t.town);

/** What Trips says of how they were found: "Grouped by place and date from photos taken more than 30 miles from home in Bozeman, Montana." */
export const homeNote = (home: TownDto, miles: number, unit: DistanceUnit) => `Grouped by place and date from photos taken more than ${awaySaid(miles, unit)} from home in ${townName(home)}.`;

/** How far from home a trip begins, kept in miles, said in the unit chosen in Settings (Jamie, 2026-12-23): "30 miles", "48 km". */
export const awaySaid = (miles: number, unit: DistanceUnit) => longDistance(Math.round(miles * KM_PER_MILE / kmPer(unit)), unit);

/** What Trips says when there is none yet. */
export const noTrips = (miles: number, unit: DistanceUnit) => `No trips yet. A trip is at least 10 photos and videos taken more than ${awaySaid(miles, unit)} from home, with no more than two days between them.`;

// Round numbers in each unit, all within the 1 to 500 miles the service takes: 1 km is nearer than that, and 805 km is 500 miles.
const MILE_STOPS: readonly number[] = [1, 2, 3, 5, 10, 15, 20, 25, 30, 40, 50, 60, 75, 100, 150, 200, 300, 500];
const KM_STOPS: readonly number[] = [2, 3, 5, 10, 15, 20, 25, 30, 40, 50, 75, 100, 150, 200, 300, 400, 500, 800].map(km => km / KM_PER_MILE);

/** The distances from home the person can choose among, round in their unit, each in miles. */
export const awayStops = (unit: DistanceUnit) => (unit === 'km' ? KM_STOPS : MILE_STOPS);

/** Which of the distances offered is nearest the one set, for where the slider stands. */
export const nearestStop = (miles: number, stops: readonly number[]) => stops.reduce((best, stop, i) => (Math.abs(stop - miles) < Math.abs(stops[best] - miles) ? i : best), 0);

/** A day of a trip, as its heading says: "Day 1 · Jul 18". */
export function dayTitle(index: number, day: string): string {
  const [, month, date] = parts(day);
  return `Day ${index + 1} · ${SHORT_MONTHS[month - 1]} ${date}`;
}

/**
 * What Make a folder says under it: where the folder goes when the computer has said where it makes them, and that
 * nothing changes on the phone.
 */
export function folderNote(trip: TripDto, computer: string, tripsFolder: string | null, device: string): string {
  const where = tripsFolder ? `${tripsFolder}/${trip.folder}` : `a folder named ${trip.folder} on ${computer}`;
  return `Puts this trip’s copies in ${where}. Nothing changes on this ${device}.`;
}

/** A pin of the travel map, in percent of its width and height. */
export interface TripPin {
  readonly id: string;
  readonly x: number;
  readonly y: number;
  readonly name: string;
  readonly photos: number;
  /** How the label under it lines up with it: from its left near the map's left edge, to its right near the right edge, and centred between. */
  readonly label: 'start' | 'middle' | 'end';
}

/** The travel map: a pin for each trip, and home. */
export interface TripMap {
  readonly pins: readonly TripPin[];
  readonly home: { readonly x: number; readonly y: number };
}

const EARTH_KM = 6371;

// So that a long name near an edge stays inside the map.
const anchor = (x: number): TripPin['label'] => (x < 25 ? 'start' : x > 75 ? 'end' : 'middle');

/**
 * Lays the trips and home out on a plain map: east to the right, north up, distances true at the middle latitude,
 * with a margin so that no pin sits on the edge. Positions are in percent.
 */
export function tripMap(trips: readonly TripDto[], home: TownDto): TripMap {
  const points = [home, ...trips];
  const lats = points.map(p => p.latitude), lons = points.map(p => p.longitude);
  const midLat = (Math.min(...lats) + Math.max(...lats)) / 2, shrink = Math.max(0.05, Math.cos(midLat * Math.PI / 180));
  const kmPerDegree = 2 * Math.PI * EARTH_KM / 360;
  const east = (lon: number) => lon * kmPerDegree * shrink, north = (lat: number) => lat * kmPerDegree;
  // At least 40 km across, so that a trip next door is not blown up to fill the map.
  const spanX = Math.max(40, east(Math.max(...lons)) - east(Math.min(...lons))), spanY = Math.max(40, north(Math.max(...lats)) - north(Math.min(...lats)));
  const margin = 0.16 * Math.max(spanX, spanY);
  const width = spanX + 2 * margin, height = spanY + 2 * margin;
  const left = (east(Math.min(...lons)) + east(Math.max(...lons))) / 2 - width / 2, top = (north(Math.min(...lats)) + north(Math.max(...lats))) / 2 + height / 2;
  const x = (p: { longitude: number }) => (east(p.longitude) - left) / width * 100, y = (p: { latitude: number }) => (top - north(p.latitude)) / height * 100;
  return {
    pins: trips.map(t => ({ id: t.id, x: x(t), y: y(t), name: t.name, photos: t.photos, label: anchor(x(t)) })),
    home: { x: x(home), y: y(home) },
  };
}
