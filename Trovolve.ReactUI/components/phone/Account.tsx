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

function AccountScreen({ notify, onClose }: { notify(message: string, kind: ToastKind): void; onClose(): void }) {
  const [asking, setAsking] = useState(false);
  return (
    <LayerScreen label="Account" onBack={onClose} frozen={asking}>
      <PushedHeader title="Account" onBack={onClose} />
      <div className="mx-auto w-full max-w-[560px] px-4 pb-6 pt-2"><AccountSettings notify={notify} onAsking={setAsking} /></div>
    </LayerScreen>
  );
}
