-- Trovolve's own tables. Nothing here points at Neon Auth's tables with a foreign key or a view, as either could stop
-- Neon from changing its own tables; a sign-in whose Neon user has gone counts for nothing when it is read.

-- An account: what a plan and devices belong to, whichever way the person signs in.
create table accounts (
  id uuid primary key default gen_random_uuid(),
  created_at timestamptz not null default now()
);

-- Which of Neon Auth's users belong to which account. A user belongs to one at most.
create table sign_ins (
  user_id uuid primary key,
  account_id uuid not null references accounts on delete cascade,
  joined_at timestamptz not null default now()
);
create index sign_ins_account on sign_ins (account_id);

-- The devices an account is signed in on. The id is the device's own, so signing in again takes no second place.
create table devices (
  account_id uuid not null references accounts on delete cascade,
  id uuid not null,
  user_id uuid not null references sign_ins on delete cascade,
  kind text not null check (kind in ('phone', 'tablet', 'computer')),
  name text not null,
  -- The key itself is never kept, only its SHA-256.
  key_hash text not null unique,
  -- When the person last proved who they are here: a password changed since ends the device's key.
  proved_at timestamptz not null,
  seen_at timestamptz not null default now(),
  primary key (account_id, id)
);
create index devices_user on devices (user_id);
