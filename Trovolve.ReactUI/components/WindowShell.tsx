import React, { createContext, useContext, useEffect, useRef } from 'react';
import { useBackLayer } from '../lib/backStack';
import { useHidingHeader } from '../lib/hidingHeader';
import type { Platform } from '../lib/phone';
import { ArrowBackIcon, ChevronBackIcon } from './phone/Icons';
import { Scrim } from './Scrim';

/**
 * The phone or tablet the windows are opened on, from its menu (About, Help, Support); none on a computer. On a phone
 * a window has the phone's own Back button, which Android's Back and iOS's swipe from the edge press too, and its header
 * starts below the status bar and slides away as the window scrolls down, as a pushed screen's does (Jamie, 2026-12-22).
 */
export const PhoneWindows = createContext<Platform | undefined>(undefined);

interface Props {
  /** What the window is, for a screen reader. */
  readonly label: string;
  /** What goes in the bar across the top, before the Esc hint and the close button. */
  readonly header: React.ReactNode;
  /** The stage on the left and the panel on the right; on a narrow screen, the stage above the panel. */
  readonly children: React.ReactNode;
  /** How wide the panel on the right is, as a Tailwind grid template for a wide screen ("lg:grid-cols-[…]"). */
  readonly columns: string;
  /** Raised above another window of the same kind that is open beneath it. */
  readonly raised?: boolean;
  onClose(): void;
}

/** The large window the comparison screens share: a scrim, a header, a stage and a panel beside it. */
export function WindowShell({ label, header, children, columns, raised = false, onClose }: Props) {
  const panel = useRef<HTMLDivElement>(null);
  const phone = useContext(PhoneWindows);
  const { headerRef, hidden, sliding } = useHidingHeader(phone !== undefined, 'bg-s1');
  useBackLayer(phone !== undefined, onClose);
  // Focus comes into the window, so that its keys work without a click first.
  useEffect(() => { panel.current?.focus(); }, []);

  return (
    // On a narrow screen the window is the whole screen, and its parts stand one under another and scroll together.
    <Scrim className={`fixed inset-0 bg-scrim lg:p-10 ${raised ? 'z-40' : 'z-30'}`} onDismiss={onClose}>
      <div ref={panel} tabIndex={-1} role="dialog" aria-modal="true" aria-label={label} className="flex h-full flex-col overflow-hidden border-line bg-s1 shadow-dialog outline-none lg:rounded-[18px] lg:border">
        {/* Narrow, the header and the parts under it scroll together, the header staying at the top (or, on a phone,
            sliding away); wide, the parts share the height there is and each scrolls its own. */}
        <div data-scrolls="" className="flex min-h-0 flex-1 flex-col overflow-y-auto lg:overflow-hidden">
          {/* The header's own parts wrap among themselves on a narrow screen. On a phone it starts below the status bar,
              which is nothing on a computer. */}
          <div ref={headerRef as React.RefObject<HTMLDivElement>} inert={hidden}
            className={`sticky top-0 z-10 flex min-h-[60px] shrink-0 items-start gap-3.5 border-b border-line bg-s1 pb-2.5 pl-4 pr-3 pt-[calc(var(--safe-t,0px)+10px)] lg:h-[72px] lg:items-center lg:py-0 lg:pl-7 lg:pr-[18px] ${sliding}`}>
            {/* No close button or Esc on a computer, where Escape and a press outside close it (Jamie, 2026-12-22). */}
            {phone && (
              <button type="button" aria-label="Back" title="Back" onClick={onClose}
                className={`-ml-1 grid h-[var(--ib)] w-[var(--ib)] shrink-0 place-items-center rounded-full text-t1 ${phone === 'ios' ? 'bg-ib-bg shadow-ib backdrop-blur-[12px] [border:var(--ib-bd)]' : ''}`}>
                {phone === 'ios' ? <ChevronBackIcon /> : <ArrowBackIcon />}
              </button>
            )}
            <div className="flex min-h-[38px] min-w-0 flex-1 flex-wrap items-center gap-x-3.5 gap-y-2 lg:flex-nowrap">{header}</div>
          </div>
          <div className={`grid shrink-0 auto-rows-max grid-cols-1 lg:min-h-0 lg:flex-1 lg:shrink lg:auto-rows-auto lg:grid-rows-[minmax(0,1fr)] lg:overflow-hidden ${columns}`}>{children}</div>
        </div>
      </div>
    </Scrim>
  );
}

/** A small key cap, for saying which key does something. */
export const Key = ({ children }: { readonly children: React.ReactNode }) => <kbd className="rounded border border-line px-1.5 font-mono">{children}</kbd>;
