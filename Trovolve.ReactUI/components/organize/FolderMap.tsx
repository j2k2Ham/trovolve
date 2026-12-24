import React, { useEffect, useState } from 'react';
import type { DistanceUnit } from '../../lib/distance';
import type { MapDot } from '../../lib/organize';
import { WindowShell } from '../WindowShell';
import { WorldMap } from '../WorldMap';
import { EnlargeIcon } from './shared';

interface DotsProps {
  readonly dots: readonly MapDot[];
  readonly focus?: string;
  /** The unit of the map's scale. */
  readonly unit: DistanceUnit;
  onFocus(key?: string): void;
}

interface Props extends DotsProps {
  /** How places were gathered into folders, said under the map. */
  readonly note: string;
}

/** The suggested folders as dots, each as large as its folder has files: small in Organize's panel, or filling a window, where every dot has its label. */
function DotsMap({ dots, focus, unit, large = false, onFocus, onEnlarge }: DotsProps & { readonly large?: boolean; onEnlarge?(): void }) {
  return (
    <WorldMap label={large ? 'Large map of the suggested folders' : 'Map of the suggested folders'} points={dots} unit={unit} padding={large ? 72 : 44} onPress={onEnlarge}
      className={`relative w-full rounded-[14px] border border-line ${large ? 'h-full' : 'h-[380px]'}`}
      corner={onEnlarge && (
        <button type="button" aria-label="Enlarge the map" title="Enlarge the map" onClick={onEnlarge}
          className="flex h-8 w-8 items-center justify-center rounded-full border border-line bg-pop text-t1 shadow-pop hover:bg-s2"><EnlargeIcon /></button>
      )}>
      {at => dots.map(d => {
        const on = d.key === focus, spot = at(d);
        return spot && (
          <span key={d.key} style={{ ...spot.style, zIndex: on ? 3 : 2 }} className="absolute h-0 w-0">
            <button type="button" title={d.tip} aria-label={d.tip} aria-pressed={on} onClick={() => onFocus(on ? undefined : d.key)}
              style={{ width: d.size, height: d.size, left: -d.size / 2, top: -d.size / 2 }}
              className={`absolute rounded-full bg-brand ${on ? 'shadow-[0_0_0_3px_var(--pop),0_0_0_5px_var(--brand)]' : 'opacity-85 shadow-[0_0_0_2px_var(--pop)]'}`} />
            {(on || d.labelled || large) && (
              <span aria-hidden style={{ [spot.across > 0.68 ? 'right' : 'left']: d.size / 2 + 6, top: -13 }}
                className={`pointer-events-none absolute whitespace-nowrap rounded-full border bg-pop px-[9px] py-[3px] text-[12px] text-t1 shadow-[0_4px_14px_var(--shadow)] ${on ? 'border-brand font-semibold' : 'border-line font-medium'}`}>{d.label}</span>
            )}
          </span>
        );
      })}
    </WorldMap>
  );
}

/** The window the map is opened large in. It closes on Esc as well as on its button and a press outside it. */
function MapWindow({ folders, children, onClose }: { readonly folders: number; readonly children: React.ReactNode; onClose(): void }) {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose(); };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);

  return (
    <WindowShell label="Map" columns="" onClose={onClose} header={(
      <>
        <span className="whitespace-nowrap text-[18px] font-semibold">Map</span>
        <span className="min-w-0 flex-1 truncate text-[14px] text-t3">{folders.toLocaleString()} suggested {folders === 1 ? 'folder' : 'folders'} · click a dot to see that folder&apos;s files</span>
      </>
    )}>
      <div className="min-h-0 min-w-0 bg-stage p-3 max-lg:h-[calc(100dvh-60px)] lg:p-5">{children}</div>
    </WindowShell>
  );
}

/**
 * The map of the suggested folders. A click on it opens it large, in a window of its own, where it does all that it
 * does small.
 */
export function FolderMap({ dots, focus, unit, note, onFocus }: Props) {
  const [large, setLarge] = useState(false);
  const close = () => setLarge(false);
  // A dot picked on the large map shows its folder's files, which are behind the window: the window is put away.
  const pick = (folder?: string) => { onFocus(folder); close(); };

  return (
    <>
      <div className="flex flex-col items-center gap-2.5 pb-2">
        <DotsMap dots={dots} focus={focus} unit={unit} onFocus={onFocus} onEnlarge={() => setLarge(true)} />
        <p className="text-center text-[12.5px] text-t3">{note} Larger places are labeled. Hover a dot for its name, click to see its files. Click the map itself to open it large. Drag to move it, and zoom with the wheel or the buttons.</p>
      </div>
      {large && <MapWindow folders={dots.length} onClose={close}><DotsMap large dots={dots} focus={focus} unit={unit} onFocus={pick} /></MapWindow>}
    </>
  );
}
