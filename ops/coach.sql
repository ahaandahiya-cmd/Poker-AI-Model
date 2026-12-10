begin;
create table tellbook_private.coach_pass (
    code_hash bytea primary key,
    issued_at timestamptz not null default now(),
    activation uuid
);
alter table tellbook_private.coach_pass enable row level security;
revoke all on tellbook_private.coach_pass from public,anon,authenticated;

-- Owner-only fulfillment. Return the redeemable value once; store just its digest.
create function tellbook_private.issue_coach_pass() returns text
language plpgsql security invoker set search_path='' as $$
declare code text := replace(gen_random_uuid()::text,'-','');
begin
    insert into tellbook_private.coach_pass(code_hash) values(sha256(convert_to(code,'UTF8')));
    return code;
end $$;
revoke all on function tellbook_private.issue_coach_pass() from public,anon,authenticated;
create function tellbook_private.redeem(code text, installation uuid) returns boolean
language plpgsql security definer set search_path='' as $$
begin
    if installation is null or code is null or code !~ '^[a-f0-9]{32}$' then return false; end if;
    update tellbook_private.coach_pass p set activation=installation
    where p.code_hash=sha256(convert_to(code,'UTF8')) and (p.activation is null or p.activation=installation);
    return found;
end $$;
create function public.tellbook_redeem(code text, installation uuid) returns boolean
language sql security invoker set search_path='' as $$ select tellbook_private.redeem(code,installation) $$;
revoke all on function tellbook_private.redeem(text,uuid),public.tellbook_redeem(text,uuid) from public, anon, authenticated;
grant execute on function tellbook_private.redeem(text,uuid),public.tellbook_redeem(text,uuid) to anon;
commit;
