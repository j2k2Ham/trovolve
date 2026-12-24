import React from 'react';

interface Props {
  /** The service is being asked which names are taken where the files would go, which Move waits for. */
  readonly checking: boolean;
  /** The line's class: its size and colour. */
  readonly className: string;
  /** What the line says the rest of the time. */
  readonly children: React.ReactNode;
}

/**
 * The line by a preview's Move button. While names are checked it says so there, in the same place, rather than in a
 * card over files that are already shown (Jamie, 2026-12-23): all but Move works meanwhile. It changes only once the
 * check has taken a moment, so that it does not flicker, and changes back at once.
 */
export function CheckingNames({ checking, className, children }: Props) {
  return (
    <p className={`grid text-center [&>*]:[grid-area:1/1] ${className}`}>
      <span className={checking ? '[animation:loading-in_.15s_.3s_reverse_both]' : ''}>{children}</span>
      {checking && <span role="status" className="[animation:loading-in_.15s_.3s_both]">Checking for names already taken…</span>}
    </p>
  );
}
