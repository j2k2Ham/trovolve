-- What the stores say each account has bought. A purchase belongs to one account at a time.

-- Set by hand in the database alone: such an account has every feature, whatever it bought.
alter table accounts add column super_admin boolean not null default false;

create table subscriptions (
  store text not null check (store in ('apple', 'google')),
  -- The store's own lasting name for the subscription: Apple's original transaction, or Google's purchase token.
  id text not null,
  account_id uuid not null references accounts on delete cascade,
  product text not null,
  started_at timestamptz not null,
  -- When it renews or ends; in the past once refunded.
  until_at timestamptz not null,
  trial boolean not null,
  renews boolean not null,
  -- Bought with a store's test account, for no money.
  test boolean not null,
  -- When the store said all this: older word never replaces newer.
  said_at timestamptz not null,
  primary key (store, id)
);
create index subscriptions_account on subscriptions (account_id);

-- The stores' notices already acted on, as a store sends one again when it is not sure that it arrived.
create table store_events (
  store text not null,
  id text not null,
  kind text not null,
  received_at timestamptz not null default now(),
  primary key (store, id)
);
create index store_events_received on store_events (received_at);
