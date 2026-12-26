import React, { useState } from 'react';
import { useAccount } from '../../lib/apiClient';
import { AccountSettings } from '../AccountSettings';
import type { ToastKind } from '../Toaster';
import { ListGroup, ListRow } from './Controls';
import { LayerScreen, PlaceContext, PushedHeader } from './Screens';

/**
 * Settings' Account on a phone or tablet: who is signed in, if anybody, opening the Account screen over everything.
 * Nothing where there are no accounts.
 */
export function AccountGroup({ notify }: { notify(message: string, kind: ToastKind): void }) {
  const account = useAccount().data;
  const [open, setOpen] = useState(false);
  if (!account?.available) return null;
  return (
    <>
      <ListGroup header="Account">
        <ListRow chevron onClick={() => setOpen(true)}>
          <span className="flex min-w-0 flex-col">Trovolve account <span className="truncate text-[13px] text-t2">{account.email ?? 'Not signed in'}</span></span>
        </ListRow>
      </ListGroup>
      {/* Over everything, Settings on a tablet included. */}
      <PlaceContext.Provider value={false}>
        {open && <AccountScreen notify={notify} onClose={() => setOpen(false)} />}
      </PlaceContext.Provider>
    </>
  );
}

interface ScreenProps {
  /** Why it was opened, when for more than the account itself. */
  readonly why?: string;
  notify(message: string, kind: ToastKind): void;
  onClose(): void;
}

/** The Account screen, over everything: signing in, and what there is once signed in. */
export function AccountScreen({ why, notify, onClose }: ScreenProps) {
  const [asking, setAsking] = useState(false);
  return (
    <LayerScreen label="Account" onBack={onClose} frozen={asking}>
      <PushedHeader title="Account" onBack={onClose} />
      <div className="mx-auto flex w-full max-w-[560px] flex-col gap-5 px-4 pb-6 pt-2">
        {why && <p className="rounded-[16px] bg-amber-soft px-4 py-3 text-[14.5px] leading-[1.4]">{why}</p>}
        <AccountSettings notify={notify} onAsking={setAsking} />
      </div>
    </LayerScreen>
  );
}
