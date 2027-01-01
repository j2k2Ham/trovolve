-- The first day the person accepted the terms of use, by the calendar of the device they accepted them on. Null until a
-- device that knows the day signs in.
alter table accounts add column terms_accepted_on date;
