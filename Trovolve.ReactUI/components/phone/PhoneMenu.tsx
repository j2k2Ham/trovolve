import React, { useEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { useBackLayer } from '../../lib/backStack';
import { usePhone } from '../../lib/phone';
import type { ThemeChoice } from '../../lib/theme';
import { Scrim } from '../Scrim';
import { CheckIcon, ChevronIcon } from './Icons';

/** What the phone's menu offers, beside the theme: each left out where it does not apply. */
export interface PhoneMenuActions {
  /** Scans the library again; offered on Clean up, as the computer offers Change folders or rescan there. */
  onScanAgain?(): void;
  onSettings(): void;
  onSupport(): void;
  onHelp(): void;
  onAbout(): void;
  /** Offers what waits in Trovolve Removed to the phone's bin; only while something waits there. */
  onMoveRemoved?(): void;
}

interface Props extends PhoneMenuActions {
  /** The button that opened it, which it drops from, or rises from when that is low on the screen. */
  readonly from: HTMLElement;
  readonly theme: ThemeChoice;
  onTheme(theme: ThemeChoice): void;
  /** How many errors this session has met, said beside Support. */
  readonly errorCount: number;
  onClose(): void;
}

const THEMES: readonly { readonly id: ThemeChoice; readonly name: string }[] = [
  { id: 'dark', name: 'Dark' },
  { id: 'light', name: 'Light' },
  { id: 'auto', name: 'Auto' },
];

/** Where the menu stands: under its button and to its right edge, or above it and from its left when the button is low. */
function placeBy(from: HTMLElement): React.CSSProperties {
  const at = from.getBoundingClientRect();
  if (at.top > window.innerHeight / 2) return { bottom: window.innerHeight - at.top + 8, left: Math.max(8, at.left) };
  return { top: at.bottom + 6, right: Math.max(8, window.innerWidth - at.right) };
}

/**
 * The menu on a phone or tablet (Jamie, 2026-12-22: always there, as on a computer): the theme, opening beneath itself,
 * Scan again on Clean up, Settings, Support, Help, About, and Move to Recently Deleted (the bin on Android) while
 * anything waits in Trovolve Removed. Choosing anything puts it away, as do a tap outside it, Escape and Back.
 */
export function PhoneMenu({ from, theme, onTheme, errorCount, onScanAgain, onSettings, onSupport, onHelp, onAbout, onMoveRemoved, onClose }: Props) {
  const { words } = usePhone();
  const [themes, setThemes] = useState(false);
  const menu = useRef<HTMLDivElement>(null);
  const [place] = useState(() => placeBy(from));
  useBackLayer(true, onClose);
  useEffect(() => {
    menu.current!.querySelector<HTMLElement>('[role^="menuitem"]')!.focus();
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose(); };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);
  const pick = (action: () => void) => () => { onClose(); action(); };
  const row = 'flex min-h-[46px] w-full items-center gap-3 px-4 text-left text-[16px] text-t1 active:bg-fill';
  const current = THEMES.find(t => t.id === theme)!.name;

  return createPortal(
    // A tap anywhere outside the menu puts it away; nothing behind it is dimmed.
    <Scrim className="fixed inset-0 z-[45] font-ui" onDismiss={onClose}>
      <div ref={menu} role="menu" aria-label="Menu" style={place}
        className="absolute flex max-h-[calc(100%-120px)] w-[260px] animate-fade-in flex-col overflow-y-auto rounded-cell bg-sheet py-1.5 shadow-pop [border:var(--bar-bd)]">
        <button type="button" role="menuitem" aria-haspopup="menu" aria-expanded={themes} onClick={() => setThemes(open => !open)} className={row}>
          <span className="flex-1">Theme</span>
          <span className="text-[14px] text-t2">{current}</span>
          <span className={`text-t3 transition-transform ${themes ? 'rotate-90' : ''}`}><ChevronIcon /></span>
        </button>
        {themes && (
          <div role="group" aria-label="Theme" className="flex flex-col pb-1">
            {THEMES.map(t => (
              <button key={t.id} type="button" role="menuitemradio" aria-checked={t.id === theme} onClick={pick(() => onTheme(t.id))} className={`${row} pl-8`}>
                <span className="flex-1">{t.name}</span>
                {t.id === theme && <span className="text-acc"><CheckIcon /></span>}
              </button>
            ))}
          </div>
        )}
        {onScanAgain && <button type="button" role="menuitem" onClick={pick(onScanAgain)} className={row}>Scan again</button>}
        <span aria-hidden className="my-1 h-px shrink-0 bg-sep" />
        <button type="button" role="menuitem" onClick={pick(onSettings)} className={row}>Settings</button>
        <button type="button" role="menuitem" onClick={pick(onSupport)} className={row}>
          <span className="flex-1">Support</span>
          {errorCount > 0 && <span className="text-[14px] text-danger-t">{errorCount === 1 ? '1 error' : `${errorCount.toLocaleString()} errors`}</span>}
        </button>
        <button type="button" role="menuitem" onClick={pick(onHelp)} className={row}>Help</button>
        <button type="button" role="menuitem" onClick={pick(onAbout)} className={row}>About Trovolve</button>
        {onMoveRemoved && <>
          <span aria-hidden className="my-1 h-px shrink-0 bg-sep" />
          <button type="button" role="menuitem" onClick={pick(onMoveRemoved)} className={`${row} text-danger-t`}>Move to {words.bin}…</button>
        </>}
      </div>
    </Scrim>,
    document.body,
  );
}
