import React from 'react';

/** A line above Clean up's results saying what they leave out for now, with what to do about it at its end. */
export function ResultsLine({ says, children }: { readonly says: string; readonly children?: React.ReactNode }) {
  return (
    <div role="status" className="flex shrink-0 flex-wrap items-center gap-x-4 gap-y-2 border-b border-line bg-s1 px-4 py-2.5 text-[14px] text-t2 lg:px-6">
      <span className="min-w-0 flex-1">{says}</span>
      {children}
    </div>
  );
}
