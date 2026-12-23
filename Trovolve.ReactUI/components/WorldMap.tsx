import 'maplibre-gl/dist/maplibre-gl.css';
import type { Map as LibreMap } from 'maplibre-gl';
import React, { useEffect, useEffectEvent, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { useAbout } from '../lib/apiClient';
import { DOUBLE_TAP_MS } from '../lib/doubleTap';
import { shortDistance, type DistanceUnit } from '../lib/distance';
import { loadMapLibrary } from '../lib/mapLibrary';
import { LOOK_PAST, fitView, mapColors, mapFonts, mapStyle, offsetIn, scaleOf, zoomOf, type MapPoint, type MapView } from '../lib/worldMap';

/** Where something drawn on the map goes. */
export interface MapSpot {
  /** Its middle, for the style of an element placed absolutely. */
  readonly style: { readonly left: string; readonly top: string };
  /** How far across the map it is, from 0 at the left to 1 at the right, for a label that must stay inside. */
  readonly across: number;
}

interface Props {
  /** What the map is called to a screen reader. */
  readonly label: string;
  /** What the map is fitted to: again when they are others, and otherwise only until the person moves it. */
  readonly points: readonly MapPoint[];
  /** The least room between a point and the edge as the map is fitted, in pixels: enough to clear the zoom buttons. */
  readonly padding?: number;
  /** Its size, corners and place on the page. */
  readonly className: string;
  /** Shows a scale in this unit, at the foot. */
  readonly unit?: DistanceUnit;
  /** A click on the map itself: not on what is drawn on it, and not the end of a drag. */
  onPress?(): void;
  /** Two taps or clicks on the map itself, which then do not zoom it. */
  onPressTwice?(): void;
  /** What stands in the corner at the top right. */
  readonly corner?: React.ReactNode;
  /** What is drawn on the map, given where a place falls on it; undefined for one out of sight. */
  children(at: (place: MapPoint) => MapSpot | undefined): React.ReactNode;
}

/** A pin just past the edge is still drawn, so that it leaves the map whole. */
const PAST_EDGE = 24;
/** What a map not laid out yet is taken to measure. */
const UNMEASURED = { width: 360, height: 360 };
const measure = (holder: HTMLElement) => (holder.clientWidth > 0 ? { width: holder.clientWidth, height: holder.clientHeight } : UNMEASURED);

const round = 'grid h-9 w-9 place-items-center rounded-full border border-line bg-pop text-[20px] leading-none text-t1 shadow-pop hover:bg-s2';

const viewOf = (map: LibreMap): MapView => ({ latitude: map.getCenter().lat, longitude: map.getCenter().lng, zoom: map.getZoom() });

/**
 * The map every program draws (Jamie, 2026-12-23): OpenStreetMap's, built into the program, to move about and zoom in,
 * with whatever is given drawn on it. Nothing about it leaves the device while no closer map is set (product.json's
 * mapDetailUrl). Where the device cannot draw it, the same things show in the same places on a plain background.
 */
export function WorldMap({ label, points, padding = 60, className, unit, onPress, onPressTwice, corner, children }: Props) {
  const detail = useAbout().data?.mapDetail ?? undefined, detailUrl = detail?.url, zoom = zoomOf(detail);
  const holder = useRef<HTMLDivElement>(null);
  const [size, setSize] = useState(UNMEASURED);
  const [map, setMap] = useState<LibreMap>();
  const [moved, setMoved] = useState<MapView>();
  // Once the person has moved the map it stays where they put it, until it is given other places.
  const theirs = useRef(false);
  const pressed = useRef({ x: 0, y: 0 });
  const pressedAt = useRef(-Infinity);
  const places = points.map(p => `${p.latitude},${p.longitude}`).join(' ');
  const view = moved ?? fitView(points, size, padding, zoom);

  const fitted = useEffectEvent(() => fitView(points, measure(holder.current!), padding, zoom));
  const fit = useEffectEvent((to: LibreMap) => {
    const { latitude, longitude, zoom: at } = fitted();
    to.jumpTo({ center: [longitude, latitude], zoom: at });
  });
  const zoomsTwice = useEffectEvent(() => onPressTwice === undefined);
  const style = useEffectEvent((closer: boolean) => mapStyle(mapColors(), mapFonts(), closer ? detail : undefined));

  useEffect(() => {
    let wanted = true, closer = detailUrl !== undefined, made: LibreMap | undefined, themes: MutationObserver | undefined;
    loadMapLibrary().then(library => {
      if (!wanted) return;
      const { latitude, longitude, zoom: at } = fitted();
      const drawn = made = new library.Map({
        container: holder.current!, style: style(closer), center: [longitude, latitude], zoom: at, maxZoom: zoom + LOOK_PAST,
        // North stays up and the map flat; one world, not one after another; and who made the map is said by the page.
        doubleClickZoom: zoomsTwice(), dragRotate: false, pitchWithRotate: false, touchPitch: false, renderWorldCopies: false, attributionControl: false,
        locale: { 'Map.Title': label },
      });
      drawn.touchZoomRotate.disableRotation();
      drawn.keyboard.disableRotation();
      drawn.on('move', () => setMoved(viewOf(drawn)));
      // Only what the person does comes with an event of the browser's own.
      drawn.on('movestart', e => { if (e.originalEvent) theirs.current = true; });
      // The closer map out of reach, as with no connection: the built-in one is drawn larger in its place, until the map is
      // next opened, rather than land with nothing on it.
      drawn.on('error', e => {
        console.warn('Part of the map could not be read.', e.error);
        if (!closer) return;
        closer = false;
        drawn.setStyle(style(closer));
      });
      themes = new MutationObserver(() => drawn.setStyle(style(closer)));
      themes.observe(document.documentElement, { attributes: true, attributeFilter: ['class', 'data-skin'] });
      setMoved(viewOf(drawn));
      setMap(drawn);
    }).catch((e: unknown) => {
      // This device cannot draw the map (it has no WebGL, or refused it): what is on it shows on a plain background.
      console.warn('The map cannot be drawn here.', e);
    });
    return () => {
      wanted = false;
      themes?.disconnect();
      made?.remove();
      setMap(undefined);
      setMoved(undefined);
    };
  }, [detailUrl, zoom, label]);

  // Other places: the map is fitted to them, wherever the person had moved it.
  useEffect(() => {
    theirs.current = false;
    if (map) fit(map);
  }, [map, places]);

  useEffect(() => {
    const watch = new ResizeObserver(() => {
      setSize(measure(holder.current!));
      if (map && !theirs.current) { map.resize(); fit(map); }
    });
    watch.observe(holder.current!);
    return () => watch.disconnect();
  }, [map]);

  function at(place: MapPoint): MapSpot | undefined {
    const { x, y } = offsetIn(view, place);
    if (Math.abs(x) > size.width / 2 + PAST_EDGE || Math.abs(y) > size.height / 2 + PAST_EDGE) return undefined;
    return { style: { left: `calc(50% + ${x.toFixed(1)}px)`, top: `calc(50% + ${y.toFixed(1)}px)` }, across: 0.5 + x / size.width };
  }
  function press(e: React.MouseEvent) {
    const still = Math.hypot(e.clientX - pressed.current.x, e.clientY - pressed.current.y) < 4;
    if (!still || (e.target as Element).closest('button, a')) return;
    onPress?.();
    const twice = e.timeStamp - pressedAt.current < DOUBLE_TAP_MS;
    pressedAt.current = twice ? -Infinity : e.timeStamp;
    if (twice) onPressTwice?.();
  }
  function nearer(by: 1 | -1) {
    theirs.current = true;
    map!.zoomTo(map!.getZoom() + by);
  }
  const scale = unit && scaleOf(view, unit);
  const drawn = children(at);

  return (
    // A click on the map is also a button in its corner, which the keyboard has.
    // eslint-disable-next-line jsx-a11y/click-events-have-key-events, jsx-a11y/no-noninteractive-element-interactions
    <div role="group" aria-label={label} data-map={map ? 'drawn' : 'plain'} onPointerDownCapture={e => { pressed.current = { x: e.clientX, y: e.clientY }; }} onClick={press}
      className={`isolate overflow-clip bg-map ${onPress ? '[&_canvas]:cursor-zoom-in' : ''} ${className}`}>
      {/* MapLibre's own styles would make this relative, leaving it with no height, and write the pins' names in a font of theirs. */}
      <div ref={holder} className="!absolute inset-0 ![font:inherit]" />
      {/* Inside the map's own element, so that a drag or the wheel over a pin moves the map as it does beside it. */}
      {map ? createPortal(drawn, map.getCanvasContainer()) : (
        <div className="absolute inset-0 [background-image:linear-gradient(var(--map-line)_1px,transparent_1px),linear-gradient(90deg,var(--map-line)_1px,transparent_1px)] [background-size:40px_40px]">{drawn}</div>
      )}
      {scale && (
        <span aria-hidden style={{ width: scale.pixels }} className="pointer-events-none absolute bottom-2.5 left-3 z-10 flex flex-col gap-0.5 whitespace-nowrap text-[11px] text-t2">
          <span className="h-1 border border-t-0 border-t2" />{shortDistance(scale.distance, unit)}
        </span>
      )}
      {corner && <div className="absolute right-2.5 top-2.5 z-10">{corner}</div>}
      {map && (
        <div className="absolute bottom-2 right-2.5 z-10 flex flex-col items-end gap-1.5">
          <button type="button" aria-label="Zoom in" title="Zoom in" disabled={view.zoom >= zoom + LOOK_PAST} onClick={() => nearer(1)} className={`${round} disabled:opacity-50`}>+</button>
          <button type="button" aria-label="Zoom out" title="Zoom out" onClick={() => nearer(-1)} className={round}>−</button>
          <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noreferrer" className="rounded bg-bg px-1.5 py-0.5 text-[11px] text-t2">© OpenStreetMap</a>
        </div>
      )}
    </div>
  );
}
