import React, { useEffect, useEffectEvent, useRef } from 'react';
import { pickRange } from '../../lib/pickRange';
import { usePhone } from '../../lib/phone';

/** How far a finger moves across before it is choosing rather than tapping or holding, in pixels. */
const DRAG_FROM = 10;
/** How near the top or foot of the screen a finger choosing makes it scroll, in pixels, and how fast at the very edge. */
const EDGE = 90, FASTEST = 16;

interface Props {
  /** The files shown, by id, in the order they are shown. */
  readonly ids: readonly string[];
  /** Dragging across tiles chooses them; without it a drag does nothing. */
  readonly choosing: boolean;
  readonly picked: ReadonlySet<string>;
  onPicked(picked: ReadonlySet<string>): void;
  /** A finger has stayed on a file for `holdSeconds` without moving. */
  onHold?(id: string): void;
  readonly children: React.ReactNode;
}

/** What a finger or the mouse is doing, from when it came down on a tile. */
interface Gesture {
  readonly id: string;
  readonly x: number;
  readonly y: number;
  readonly before: ReadonlySet<string>;
  readonly pointer: number;
  /** Where it is now. */
  at: { x: number; y: number };
  dragging: boolean;
  hold?: ReturnType<typeof setTimeout>;
  scroll?: ReturnType<typeof setInterval>;
}

const tileAt = (x: number, y: number) => document.elementFromPoint(x, y)?.closest<HTMLElement>('[data-pick]')?.dataset.pick;

/**
 * Around grids of tiles, choosing them as a phone's own photos do (Jamie, 2026-12-23): a finger drawn across tiles
 * chooses every file from the one it started on to the one under it, or lets go of them when the first was chosen; drawn
 * into another row it takes that row's files up to it, and near the top or foot it scrolls. A finger moving up or down
 * at first scrolls the page as ever. A finger that stays on a file for `holdSeconds` (product.json, 2) opens what can be
 * done with it, in place of the phone's own menu for pictures, which came too soon and stopped a drag.
 */
export function PickArea({ ids, choosing, picked, onPicked, onHold, children }: Props) {
  const { timings } = usePhone();
  const box = useRef<HTMLDivElement>(null);
  const now = useRef<Gesture>(undefined);
  // The click that ends a drag or a hold is not a tap on the tile under it.
  const swallow = useRef(false);

  const choose = useEffectEvent((g: Gesture) => {
    const over = tileAt(g.at.x, g.at.y);
    if (over !== undefined && ids.includes(over)) onPicked(pickRange(ids, g.before, g.id, over));
  });
  const held = useEffectEvent((id: string) => onHold?.(id));
  const begins = useEffectEvent((e: PointerEvent) => {
    swallow.current = false;
    const id = (e.target as Element).closest<HTMLElement>('[data-pick]')?.dataset.pick;
    if (id === undefined || e.button !== 0) return;
    const g: Gesture = { id, x: e.clientX, y: e.clientY, before: picked, pointer: e.pointerId, at: { x: e.clientX, y: e.clientY }, dragging: false };
    g.hold = setTimeout(() => {
      now.current = undefined;
      swallow.current = true;
      held(id);
    }, timings.holdSeconds * 1000);
    now.current = g;
  });
  const moves = useEffectEvent((e: PointerEvent) => {
    const g = now.current;
    if (!g || g.pointer !== e.pointerId) return;
    g.at = { x: e.clientX, y: e.clientY };
    if (!g.dragging) {
      if (Math.hypot(g.at.x - g.x, g.at.y - g.y) < DRAG_FROM) return;
      clearTimeout(g.hold);
      // A finger scrolls up and down, which the page takes for itself; a mouse has nothing to scroll by dragging.
      if (!choosing || (e.pointerType !== 'mouse' && Math.abs(g.at.y - g.y) > Math.abs(g.at.x - g.x))) { now.current = undefined; return; }
      g.dragging = true;
      const scroller = box.current!.closest<HTMLElement>('[data-scrolls]');
      if (scroller) g.scroll = setInterval(() => {
        const { top, bottom } = scroller.getBoundingClientRect();
        const past = g.at.y < top + EDGE ? g.at.y - (top + EDGE) : Math.max(0, g.at.y - (bottom - EDGE));
        if (past === 0) return;
        scroller.scrollTop += Math.max(-1, Math.min(1, past / EDGE)) * FASTEST;
        choose(g);
      }, 16);
    }
    choose(g);
  });

  useEffect(() => {
    const area = box.current!;
    const ends = () => {
      const g = now.current;
      if (!g) return;
      clearTimeout(g.hold);
      clearInterval(g.scroll);
      swallow.current = g.dragging;
      now.current = undefined;
    };
    // Once choosing, the page must not take the finger for a scroll; only a listener that is not passive can say so.
    const touch = (e: TouchEvent) => { if (now.current?.dragging && e.cancelable) e.preventDefault(); };
    const click = (e: MouseEvent) => {
      if (!swallow.current) return;
      swallow.current = false;
      e.preventDefault();
      e.stopPropagation();
    };
    // The browser's own menu for a picture, which a long press opens on Android.
    const menu = (e: Event) => e.preventDefault();
    const down = (e: PointerEvent) => begins(e), move = (e: PointerEvent) => moves(e);
    area.addEventListener('pointerdown', down);
    area.addEventListener('touchmove', touch, { passive: false });
    area.addEventListener('click', click, true);
    area.addEventListener('contextmenu', menu);
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', ends);
    window.addEventListener('pointercancel', ends);
    return () => {
      ends();
      area.removeEventListener('pointerdown', down);
      area.removeEventListener('touchmove', touch);
      area.removeEventListener('click', click, true);
      area.removeEventListener('contextmenu', menu);
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', ends);
      window.removeEventListener('pointercancel', ends);
    };
  }, []);

  return <div ref={box} className={`select-none [-webkit-touch-callout:none] [&_img]:[-webkit-touch-callout:none] ${choosing ? 'touch-pan-y' : ''}`}>{children}</div>;
}
