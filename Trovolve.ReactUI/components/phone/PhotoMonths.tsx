import React, { memo, useEffect, useMemo, useRef, useState } from 'react';
import { organizeThumbnailUrl } from '../../lib/apiClient';
import { formatDuration } from '../../lib/format';
import { byMonth, items, monthName } from '../../lib/library';
import { usePhone } from '../../lib/phone';
import type { OrganizeFileDto } from '../../types';
import { MonthHeader, PhotoGrid } from './PhotoGrid';

/** How many files are drawn or left undrawn together: whole rows on a phone (three across) and a tablet (eight). */
export const PART = 120;

/** How many parts are drawn before the page knows which are near what is seen. */
const FIRST_PARTS = 2;

interface PartProps {
  readonly files: readonly OrganizeFileDto[];
  /** Drawn at once, as it is among the first. */
  readonly first: boolean;
  readonly selecting?: boolean;
  readonly selected?: ReadonlySet<string>;
  readonly backedUp?: ReadonlySet<string>;
  onTap(id: string): void;
}

/**
 * A part of a month's grid, drawn only while it is near what is seen: a library of thousands is never drawn whole, and
 * undrawn it takes the very room it would, so that the scroll bar can go anywhere at once (Jamie, 2026-12-23).
 */
const Part = memo(function Part({ files, first, selecting, selected, backedUp, onTap }: PartProps) {
  const { tablet } = usePhone();
  const box = useRef<HTMLDivElement>(null);
  const [near, setNear] = useState(first);
  useEffect(() => {
    const watch = new IntersectionObserver(seen => setNear(seen.at(-1)!.isIntersecting), { root: box.current!.closest('[data-scrolls]'), rootMargin: '1200px 0px' });
    watch.observe(box.current!);
    return () => watch.disconnect();
  }, []);
  const across = tablet ? 8 : 3, rows = Math.ceil(files.length / across);
  // Square tiles with 2 px between: a row is the width less its gaps, over how many are across.
  const room = `calc(${(100 * rows) / across}% + ${2 * (rows - 1) - (2 * rows * (across - 1)) / across}px)`;
  return (
    <div ref={box}>
      {near
        ? <PhotoGrid part selecting={selecting} selected={selected} onTap={onTap}
            items={files.map(f => ({ id: f.id, name: f.name, waiting: f.waiting, isVideo: f.isVideo, thumbnail: organizeThumbnailUrl(f.id), duration: f.durationSeconds == null ? undefined : formatDuration(f.durationSeconds), backedUp: backedUp?.has(f.id) }))} />
        : <div aria-hidden className="bg-fill" style={{ paddingTop: room }} />}
    </div>
  );
});

interface Props extends Omit<PartProps, 'first'> {
  readonly files: readonly OrganizeFileDto[];
}

/** Pictures and videos, latest first, by month, as Library and the screens that choose from it show them. */
export function PhotoMonths({ files, ...rest }: Props) {
  const { tablet } = usePhone();
  const months = useMemo(() => {
    let parts = 0;
    return byMonth(files).map(({ month, files: all }) => ({
      month, count: all.length,
      parts: Array.from({ length: Math.ceil(all.length / PART) }, (_, i) => ({ files: all.slice(i * PART, (i + 1) * PART), first: parts++ < FIRST_PARTS })),
    }));
  }, [files]);
  return <>
    {months.map(m => (
      <section key={m.month} aria-label={monthName(m.month)} data-month={monthName(m.month)}>
        <MonthHeader month={monthName(m.month)} count={items(m.count)} />
        <div className={`flex flex-col gap-[2px] ${tablet ? 'mx-4 overflow-hidden rounded-[14px]' : ''}`}>
          {m.parts.map(p => <Part key={p.files[0].id} files={p.files} first={p.first} {...rest} />)}
        </div>
      </section>
    ))}
  </>;
}
