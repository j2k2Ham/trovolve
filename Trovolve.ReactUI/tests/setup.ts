import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterEach, vi } from 'vitest';

// Newer versions of Node bring a localStorage of their own that is not usable without a file to back it,
// and it hides the test browser's. The tests get a plain one that forgets everything between tests.
class MemoryStorage {
  private items = new Map<string, string>();
  getItem(key: string) { return this.items.get(key) ?? null; }
  setItem(key: string, value: string) { this.items.set(key, String(value)); }
  clear() { this.items.clear(); }
}
Object.defineProperty(globalThis, 'localStorage', { value: new MemoryStorage(), configurable: true, writable: true });
Object.defineProperty(globalThis, 'sessionStorage', { value: new MemoryStorage(), configurable: true, writable: true });

// The test browser cannot be asked whether its system is set to light, which the Auto theme follows: it says dark.
// A test of the theme stands in its own answer with vi.stubGlobal('matchMedia', …).
Object.defineProperty(window, 'matchMedia', {
  configurable: true, writable: true,
  value: (query: string) => ({ media: query, matches: false, addEventListener() {}, removeEventListener() {} }),
});

// The test browser has no IntersectionObserver; Library's stand-in sees nothing come into view unless a test says so.
class NoIntersections { observe() {} disconnect() {} }
Object.defineProperty(window, 'IntersectionObserver', { configurable: true, writable: true, value: NoIntersections });

// The test browser lays nothing out, so nothing ever changes size; a test of what does says so itself.
class NoSizes { observe() {} disconnect() {} }
Object.defineProperty(window, 'ResizeObserver', { configurable: true, writable: true, value: NoSizes });

// The test browser cannot draw a map: its library never arrives, and what is on a map shows on the plain background, in
// the same places. The map's own tests bring a stand-in of the library (tests/components/WorldMap.test.tsx).
vi.mock('../lib/mapLibrary', () => ({ loadMapLibrary: () => new Promise(() => {}) }));

// Every test starts with the service saying the note asking for a backup was accepted, as nearly all are of what comes
// after it; its own tests stand in their own answer through the API client. Every other request goes as before.
const realFetch = globalThis.fetch;
const terms = { ok: true, json: async () => ({ accepted: '2026-11-22' }) } as Response;
const accepted = () => vi.stubGlobal('fetch', (url: RequestInfo | URL, init?: RequestInit) => (String(url).endsWith('/terms') ? Promise.resolve(terms) : realFetch(url, init)));
accepted();

afterEach(() => {
  localStorage.clear();
  sessionStorage.clear();
  cleanup();
  vi.restoreAllMocks();
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.unstubAllEnvs();
  accepted();
});
