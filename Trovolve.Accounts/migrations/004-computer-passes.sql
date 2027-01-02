-- The pass a phone or tablet has asked for, with which a computer signs in to its account once: one a device at a time,
-- gone once it is used or the device that asked for it is signed out. The pass itself is never kept, only its SHA-256.
create table computer_passes (
  account_id uuid not null,
  device_id uuid not null,
  pass_hash text not null unique,
  made_at timestamptz not null default now(),
  primary key (account_id, device_id),
  foreign key (account_id, device_id) references devices on delete cascade
);
