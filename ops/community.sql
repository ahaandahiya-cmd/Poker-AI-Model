-- Run once in a dedicated Supabase project as the project owner.
begin;
create schema if not exists tellbook_private;
revoke all on schema tellbook_private from public, anon, authenticated;
create table tellbook_private.receipt (
    batch uuid primary key,
    received date not null default (current_timestamp at time zone 'UTC')::date
);
create index receipt_age on tellbook_private.receipt(received);
create table tellbook_private.bucket (
    day date not null,
    holdout boolean not null,
    batches integer not null,
    counts bigint[] not null,
    primary key(day,holdout)
);
alter table tellbook_private.receipt enable row level security;
alter table tellbook_private.bucket enable row level security;
revoke all on all tables in schema tellbook_private from public, anon, authenticated;
-- A narrow definer entry point can update the private counters without granting table access.
create function tellbook_private.submit(batch_id uuid, counts integer[]) returns boolean
language plpgsql security definer set search_path='' as $$
declare
    today date := (current_timestamp at time zone 'UTC')::date;
    total integer;
    test_set boolean;
begin
    if batch_id is null or counts is null or array_ndims(counts) is distinct from 1
       or array_lower(counts,1)<>1 or cardinality(counts)<>24
       or exists(select 1 from unnest(counts) n where n is null or n<0 or n>64) then
        raise exception 'invalid aggregate';
    end if;
    select sum(n) into total from unnest(counts) n;
    if total<64 or total>128 then raise exception 'invalid decision total'; end if;
    perform pg_advisory_xact_lock(791353021);
    if exists(select 1 from tellbook_private.receipt r where r.batch=batch_id) then return true; end if;
    if (select coalesce(sum(batches),0) from tellbook_private.bucket where day=today)>=2000 then
        raise exception 'daily capacity reached';
    end if;
    insert into tellbook_private.receipt(batch) values(batch_id);
    -- Assignment is independent of the submitted counts and randomized on first acceptance.
    test_set := random()<0.2;
    insert into tellbook_private.bucket as b values(today,test_set,1,counts::bigint[])
    on conflict(day,holdout) do update set batches=b.batches+1,
        counts=array(select b.counts[i]+excluded.counts[i] from generate_series(1,24) i order by i);
    delete from tellbook_private.receipt where received<today-35;
    delete from tellbook_private.bucket where day<today-180;
    return true;
end $$;
create function public.tellbook_submit(batch_id uuid, counts integer[]) returns boolean
language sql security invoker set search_path='' as $$ select tellbook_private.submit(batch_id,counts) $$;
-- Maintenance can retrieve pooled counts only for completed UTC weeks. Suppress small cohorts.
create function tellbook_private.snapshot() returns jsonb
language sql stable security definer set search_path='' as $$
with data as (select * from tellbook_private.bucket
    where day>=((current_timestamp at time zone 'UTC')::date-180)
    and day<date_trunc('week',current_timestamp at time zone 'UTC')::date),
groups as (select holdout,sum(batches) as n from data group by holdout),
bins as (select holdout,i,sum(counts[i]) as n from data cross join generate_series(1,24) i group by holdout,i),
vectors as (select holdout,jsonb_agg(n order by i) as v from bins group by holdout)
select case when coalesce((select n from groups where not holdout),0)>=32
    and coalesce((select n from groups where holdout),0)>=12
    then jsonb_build_object('ready',true,'train',(select v from vectors where not holdout),
        'holdout',(select v from vectors where holdout))
    else jsonb_build_object('ready',false) end
$$;
create function public.tellbook_snapshot() returns jsonb
language sql stable security invoker set search_path='' as $$ select tellbook_private.snapshot() $$;
revoke all on all functions in schema tellbook_private from public;
revoke all on function public.tellbook_submit(uuid,integer[]),public.tellbook_snapshot() from public;
grant usage on schema tellbook_private to anon;
grant execute on function tellbook_private.submit(uuid,integer[]),tellbook_private.snapshot(),
    public.tellbook_submit(uuid,integer[]),public.tellbook_snapshot() to anon;
commit;
